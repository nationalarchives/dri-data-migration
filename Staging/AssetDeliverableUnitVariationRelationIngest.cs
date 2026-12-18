using Api;
using Microsoft.Extensions.Logging;
using Rdf;
using System.Text.Json;
using System.Web;
using System.Xml;
using VDS.RDF;

namespace Staging;

internal class AssetDeliverableUnitVariationRelationIngest(ILogger logger, ICacheClient cacheClient)
{
    private readonly JsonSerializerOptions jsonSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /* 
     * Following 3 assets are known to have redactions duplicated in the LEV 2 data. We use this list to compare and select only 
     * one (preferred one is where filname starts with catalogue reference for consistency with others). This is bit of a hack based 
     * on knowing the data, but feels simplest for the purpose
     */
    private static readonly Dictionary<string, string> AssetIDsWithKnownRedactionDuplicatesOfLev2 = new(StringComparer.OrdinalIgnoreCase)
    {
        ["74c11dbc-c294-46bd-97ea-d40aa0f22958"] = "17c09cf2-bbf4-4667-a815-a3470dcf6107",
        ["d2d0113d-fb08-490f-ae8d-e0c15ef53907"] = "6c9377f2-5210-4c0b-a06e-cc057dee987c",
        ["7012248f-3b69-472e-8d57-35ab601f9806"] = "2ec6240e-ef32-41be-823a-03f16d150e23"
    };

    internal async Task AddVariationRelationsAsync(IGraph graph, IGraph rdf, IUriNode id,
        XmlDocument doc, string filesJson, string reference, CancellationToken cancellationToken)
    {
        var files = JsonSerializer.Deserialize<List<RelationVariation>>(filesJson, jsonSerializerOptions);
        await BuildAsync(graph, rdf, id, doc, files, IngestVocabulary.HasRedactedFile, Vocabulary.RedactedVariationSequence, cancellationToken);
        await BuildAsync(graph, rdf, id, doc, files, IngestVocabulary.HasPresentationManifestationFile, Vocabulary.PresentationVariationSequence, cancellationToken);
        if ((reference.StartsWith("LEV/2/", StringComparison.OrdinalIgnoreCase) ||
             reference.StartsWith("LEV 2/", StringComparison.OrdinalIgnoreCase)) &&
            !rdf.GetTriplesWithPredicate(IngestVocabulary.HasRedactedFile).Any() &&
            !rdf.GetTriplesWithPredicate(IngestVocabulary.HasPresentationManifestationFile).Any())
        {
            await AddLevRedactionsAsync(graph, id, files, cancellationToken);
        }
    }

    /*
     * For LEV 2 assets, the redacted variations are not explicitly listed in the XML, so we have to figure them out.
     * From examining the data, we concluded that all redactions have files under a path `RED 1`. As a result, we are 
     * using that path ref to identify redactions. We then add them to the graph with the correct sequence.
     */
    private async Task AddLevRedactionsAsync(IGraph graph, IUriNode asset, List<RelationVariation>? files,
        CancellationToken cancellationToken)
    {
        if (files is null)
        {
            throw new InvalidOperationException("LEV 2 asset file list is missing.");
        }

        // split the path into segments and check that one of the folders is "RED 1"
        var candidates = files.Where(f => f.Location.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
                .Any(part => part.Equals("RED 1", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f.Id, StringComparer.OrdinalIgnoreCase).ToList();

        var sequence = 0;
        foreach (var file in candidates)
        {
            var variation = await cacheClient.CacheFetch(CacheEntityKind.Variation, file.Id, cancellationToken)
                ?? throw new InvalidOperationException($"LEV 2 variation {file.Id} could not be resolved.");
            if (AssetIDsWithKnownRedactionDuplicatesOfLev2.TryGetValue(file.Id, out var preferredId))
            {
                if (!candidates.Any(f => f.Id.Equals(preferredId, StringComparison.OrdinalIgnoreCase) &&
                    f.Name.StartsWith("LEV", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException($"Preferred LEV 2 variation {preferredId} for duplicate {file.Id} is missing.");
                }
                graph.Assert(asset, Vocabulary.AssetHasExcludedVariation, variation);
            }
            else
            {
                graph.Assert(asset, Vocabulary.AssetHasVariation, variation);
                GraphAssert.Integer(graph, variation, ++sequence, Vocabulary.RedactedVariationSequence);
            }
        }
    }

    private async Task BuildAsync(IGraph graph, IGraph rdf, IUriNode id, XmlDocument doc, List<RelationVariation>? files,
        IUriNode relationshipPredicate, IUriNode sequencePredicate, CancellationToken cancellationToken)
    {
        var variations = rdf.GetTriplesWithPredicate(relationshipPredicate).Select(t => t.Object).Cast<ILiteralNode>();
        if (variations.Any())
        {
            var namespaceManager = new XmlNamespaceManager(doc.NameTable);
            namespaceManager.AddNamespace("tna", IngestVocabulary.TnaNamespace.ToString());
            var xmlFiles = doc.SelectNodes($"descendant::tna:{relationshipPredicate.Uri.TrimmedFragment()!}", namespaceManager);
            if (xmlFiles is null)
            {
                return;
            }
            foreach (var variation in variations)
            {
                var variationId = GetVariationId(variation.Value, files);
                IUriNode? relatedVariation = null;
                if (variationId is not null)
                {
                    relatedVariation = await cacheClient.CacheFetch(CacheEntityKind.Variation, variationId, cancellationToken);
                }
                if (relatedVariation is not null)
                {
                    var foundFile = AssertRelation(graph, id, relatedVariation, xmlFiles, variation.Value, sequencePredicate); ;
                    if (!foundFile)
                    {
                        logger.UnableEstablishRelatedVariationSequence(variation.Value);
                    }
                }
                else
                {
                    logger.RelatedVariationMissing(variation.Value);
                }
            }
        }
    }

    private static bool AssertRelation(IGraph graph, IUriNode id, IUriNode relatedVariation,
        XmlNodeList xmlFiles, string variation, IUriNode sequencePredicate)
    {
        graph.Assert(id, Vocabulary.AssetHasVariation, relatedVariation);
        var foundFile = false;
        for (int i = 0; i < xmlFiles.Count; i++)
        {
            if (xmlFiles.Item(i)?.InnerText.Equals(variation) == true)
            {
                foundFile = true;
                GraphAssert.Integer(graph, relatedVariation, i + 1, sequencePredicate);
                break;
            }
        }

        return foundFile;
    }

    private static string? GetVariationId(string variation, List<RelationVariation>? files)
    {
        var decodedPath = HttpUtility.UrlDecode(variation);
        var variationName = GetPartialPath(decodedPath);

        return files?.SingleOrDefault(f => f.Name == variationName && HasPathPartialMatch(decodedPath, f.Location))?.Id;
    }

    private static string GetPartialPath(string path) => path.Substring(path.LastIndexOf('/') + 1);

    private sealed record RelationVariation(string Id, string Location, string Name);

    private static bool HasPathPartialMatch(string fullPath, string partialPath)
    {
        var fullPathSegments = fullPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return partialPath.Split('/', StringSplitOptions.RemoveEmptyEntries).All(p =>
            fullPathSegments.Contains(p) || fullPathSegments.Contains(p.Replace(' ', '_')));
    }
}
