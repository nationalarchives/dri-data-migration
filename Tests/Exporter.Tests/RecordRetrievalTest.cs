using Api;
using FluentAssertions;
using Microsoft.Extensions.Logging.Testing;
using Moq;
using VDS.RDF;
using VDS.RDF.Nodes;
using VDS.RDF.Query;

namespace Exporter.Tests;

[TestClass]
public sealed class RecordRetrievalTest
{
    [TestMethod]
    public async Task RedactionOfRetainedOriginalUsesDefaultHeldByOnlyForRedactedRecord()
    {
        var (graph, asset, original, redacted, presentation) = CreateAsset();
        AddRetentionReview(graph, original);

        var records = await GetRecords(graph, asset);

        records.Should().ContainSingle(r => r.Reference == "ABC 123" && r.HeldBy == "Creating department");
        records.Should().ContainSingle(r => r.Reference == "ABC 123/1" && r.HeldBy == "The National Archives, Kew");
        records.Should().ContainSingle(r => r.Reference == "ABC 123/2" && r.HeldBy == "Creating department");
    }

    [TestMethod]
    public async Task RedactionWithoutOriginalRetentionKeepsHeldBy()
    {
        var (graph, asset, original, redacted, presentation) = CreateAsset();
        AddRetentionReview(graph, redacted);
        AddRetentionReview(graph, presentation);

        var records = await GetRecords(graph, asset);

        records.Should().ContainSingle(r => r.Reference == "ABC 123/1" && r.HeldBy == "Creating department");
    }

    [TestMethod]
    public async Task PastRetentionRestrictionDoesNotAffectRedaction()
    {
        var (graph, asset, original, redacted, presentation) = CreateAsset();
        var pastReview = AddRetentionReview(graph, original);
        var currentReview = graph.CreateUriNode(new Uri("http://example.com/current-review"));
        graph.Assert(original, Vocabulary.VariationHasSensitivityReview, currentReview);
        graph.Assert(currentReview, Vocabulary.SensitivityReviewHasPastSensitivityReview, pastReview);

        var records = await GetRecords(graph, asset);

        records.Should().ContainSingle(r => r.Reference == "ABC 123/1" && r.HeldBy == "Creating department");
    }

    private static async Task<List<RecordOutput>> GetRecords(IGraph graph, IUriNode asset)
    {
        var client = new Mock<IExportSparqlClient>();
        client.Setup(c => c.GetGraphAsync(It.IsAny<string>(), It.IsAny<object>(), CancellationToken.None))
            .ReturnsAsync((string sparql, object id, CancellationToken _) =>
            {
                var query = new SparqlParameterizedString(sparql);
                query.SetParameter("id", new UriNode((Uri)id));
                return (IGraph)graph.ExecuteQuery(query);
            });
        var retrieval = new RecordRetrieval(new FakeLogger<RecordRetrieval>(), client.Object);
        return (await retrieval.GetRecordAsync(asset, CancellationToken.None)).ToList();
    }

    private static (Graph Graph, IUriNode Asset, IUriNode Original, IUriNode Redacted, IUriNode Presentation) CreateAsset()
    {
        var graph = new Graph();
        var asset = graph.CreateUriNode(new Uri("http://example.com/asset"));
        var subset = graph.CreateUriNode(new Uri("http://example.com/subset"));
        var retention = graph.CreateUriNode(new Uri("http://example.com/retention"));
        var body = graph.CreateUriNode(new Uri("http://example.com/body"));
        graph.Assert(asset, Vocabulary.AssetDriId, new LiteralNode("11111111-1111-1111-1111-111111111111"));
        graph.Assert(asset, Vocabulary.AssetReference, new LiteralNode("ABC/123"));
        graph.Assert(asset, Vocabulary.AssetHasSubset, subset);
        graph.Assert(asset, Vocabulary.AssetHasRetention, retention);
        graph.Assert(retention, Vocabulary.ImportLocation, new LiteralNode("location"));
        graph.Assert(retention, Vocabulary.RetentionHasFormalBody, body);
        graph.Assert(body, Vocabulary.FormalBodyName, new LiteralNode("Creating department"));

        var original = AddVariation(graph, asset, "original");
        var redacted = AddVariation(graph, asset, "redacted");
        var presentation = AddVariation(graph, asset, "presentation");
        graph.Assert(redacted, Vocabulary.RedactedVariationSequence, new LongNode(1));
        graph.Assert(presentation, Vocabulary.PresentationVariationSequence, new LongNode(2));
        return (graph, asset, original, redacted, presentation);
    }

    private static IUriNode AddVariation(IGraph graph, IUriNode asset, string name)
    {
        var variation = graph.CreateUriNode(new Uri($"http://example.com/{name}"));
        graph.Assert(asset, Vocabulary.AssetHasVariation, variation);
        graph.Assert(variation, Vocabulary.VariationDriId, new LiteralNode(name));
        graph.Assert(variation, Vocabulary.VariationName, new LiteralNode(name));
        graph.Assert(variation, Vocabulary.VariationDriManifestationId, new LiteralNode(name));
        graph.Assert(variation, Vocabulary.VariationSizeBytes, new LongNode(1));
        return variation;
    }

    private static IUriNode AddRetentionReview(IGraph graph, IUriNode variation)
    {
        var review = graph.CreateUriNode(new Uri($"{variation.Uri}/review"));
        var restriction = graph.CreateUriNode(new Uri($"{variation.Uri}/restriction"));
        var retention = graph.CreateUriNode(new Uri($"{variation.Uri}/retention"));
        graph.Assert(variation, Vocabulary.VariationHasSensitivityReview, review);
        graph.Assert(review, Vocabulary.SensitivityReviewHasSensitivityReviewRestriction, restriction);
        graph.Assert(restriction, Vocabulary.SensitivityReviewRestrictionHasRetentionRestriction, retention);
        return review;
    }
}
