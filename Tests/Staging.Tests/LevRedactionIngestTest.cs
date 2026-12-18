using Api;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;
using System.Xml;
using VDS.RDF;

namespace Staging.Tests;

[TestClass]
public sealed class LevRedactionIngestTest
{
    private static readonly IUriNode Asset = new UriNode(new Uri("http://example.com/asset"));
    private static readonly IUriNode Redaction = new UriNode(new Uri("http://example.com/redaction"));
    private static readonly IUriNode Duplicate = new UriNode(new Uri("http://example.com/duplicate"));
    private const string PreferredId = "6c9377f2-5210-4c0b-a06e-cc057dee987c";
    private const string DuplicateId = "d2d0113d-fb08-490f-ae8d-e0c15ef53907";

    [TestMethod]
    public async Task LevRedDirectoryIsAssignedASequence()
    {
        var cache = new Mock<ICacheClient>();
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, "red", CancellationToken.None)).ReturnsAsync(Redaction);
        var graph = await IngestAsync(cache, "LEV/2/CCFR/Z", [("red", "RED 1", "LEV-2-CCFR-Z-1.pdf")]);

        graph.ContainsTriple(new Triple(Asset, Vocabulary.AssetHasVariation, Redaction)).Should().BeTrue();
        graph.GetTriplesWithSubjectPredicate(Redaction, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("1");
    }

    [TestMethod]
    public async Task OtherSeriesDoNotUseRedDirectoryFallback()
    {
        var cache = new Mock<ICacheClient>(MockBehavior.Strict);
        var graph = await IngestAsync(cache, "LEV/20/CCFR/Z", [("red", "RED 1", "red.pdf")]);

        graph.Triples.Should().BeEmpty();
    }

    [TestMethod]
    public async Task MultipleRedactionsHaveStableDistinctSequences()
    {
        var cache = new Mock<ICacheClient>();
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, "a", CancellationToken.None)).ReturnsAsync(Redaction);
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, "b", CancellationToken.None)).ReturnsAsync(Duplicate);
        var graph = await IngestAsync(cache, "LEV 2/EXAMPLE/Z", [("b", "RED 1", "b.pdf"), ("a", "RED 1", "a.pdf")]);

        graph.GetTriplesWithSubjectPredicate(Redaction, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("1");
        graph.GetTriplesWithSubjectPredicate(Duplicate, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("2");
    }

    [TestMethod]
    public async Task MissingVariationFailsExplicitly()
    {
        var cache = new Mock<ICacheClient>();
        Func<Task> action = async () => await IngestAsync(cache, "LEV/2/CCFR/Z", [("missing", "RED 1", "red.pdf")]);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*missing*could not be resolved*");
    }

    [TestMethod]
    public async Task ExplicitRedactionIsNotOverridden()
    {
        var cache = new Mock<ICacheClient>();
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, "red", CancellationToken.None)).ReturnsAsync(Redaction);
        var graph = await IngestAsync(cache, "LEV/2/CCFR/Z", [("red", "RED 1", "red.pdf")], true);

        graph.GetTriplesWithSubjectPredicate(Redaction, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("1");
        cache.Verify(c => c.CacheFetch(CacheEntityKind.Variation, "red", CancellationToken.None), Times.Once);
    }

    [TestMethod]
    [DataRow("LEV/2/CCLF/Z", "6c9377f2-5210-4c0b-a06e-cc057dee987c", "d2d0113d-fb08-490f-ae8d-e0c15ef53907")]
    [DataRow("LEV/2/CB4V/Z", "17c09cf2-bbf4-4667-a815-a3470dcf6107", "74c11dbc-c294-46bd-97ea-d40aa0f22958")]
    [DataRow("LEV/2/CFQW/Z", "2ec6240e-ef32-41be-823a-03f16d150e23", "7012248f-3b69-472e-8d57-35ab601f9806")]
    public async Task KnownDuplicateIsExcludedAndLevFileIsKept(string reference, string preferredId, string duplicateId)
    {
        var cache = new Mock<ICacheClient>();
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, preferredId, CancellationToken.None)).ReturnsAsync(Redaction);
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, duplicateId, CancellationToken.None)).ReturnsAsync(Duplicate);
        var graph = await IngestAsync(cache, reference, [
            (duplicateId, "RED 1", "other.pdf"),
            (preferredId, "RED 1", "LEV preferred.pdf")]);

        graph.ContainsTriple(new Triple(Asset, Vocabulary.AssetHasExcludedVariation, Duplicate)).Should().BeTrue();
        graph.ContainsTriple(new Triple(Asset, Vocabulary.AssetHasVariation, Redaction)).Should().BeTrue();
        graph.GetTriplesWithSubjectPredicate(Redaction, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("1");
        graph.GetTriplesWithSubjectPredicate(Duplicate, Vocabulary.RedactedVariationSequence).Should().BeEmpty();
    }

    [TestMethod]
    public async Task MissingPreferredDuplicateFailsExplicitly()
    {
        var cache = new Mock<ICacheClient>();
        cache.Setup(c => c.CacheFetch(CacheEntityKind.Variation, DuplicateId, CancellationToken.None)).ReturnsAsync(Duplicate);
        Func<Task> action = async () => await IngestAsync(cache, "LEV/2/CCLF/Z", [(DuplicateId, "RED 1", "LEV 2-CCLF-Z .PDF")]);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Preferred LEV 2 variation*");
    }

    private static async Task<Graph> IngestAsync(Mock<ICacheClient> cache, string reference,
        (string id, string location, string name)[] files, bool explicitRedaction = false)
    {
        var graph = new Graph();
        var rdf = new Graph();
        var doc = new XmlDocument();
        doc.LoadXml(explicitRedaction
            ? "<root xmlns:tna='http://nationalarchives.gov.uk/metadata/tna#'><tna:hasRedactedFile>RED 1/red.pdf</tna:hasRedactedFile></root>"
            : "<root />");
        if (explicitRedaction)
        {
            rdf.Assert(Asset, IngestVocabulary.HasRedactedFile, new LiteralNode("RED 1/red.pdf"));
        }
        var json = JsonSerializer.Serialize(files.Select(f => new { f.id, f.location, f.name }));
        var ingest = new AssetDeliverableUnitVariationRelationIngest(NullLogger.Instance, cache.Object);
        await ingest.AddVariationRelationsAsync(graph, rdf, Asset, doc, json, reference, CancellationToken.None);
        return graph;
    }
}
