using Api;
using Exporter;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VDS.RDF;
using VDS.RDF.Nodes;
using VDS.RDF.Query;
using VDS.RDF.Query.Datasets;
using VDS.RDF.Parsing;

namespace Staging.Tests;

[TestClass]
public sealed class LevRedactionExportQueryTest
{
    [TestMethod]
    [DataRow("ExportJson")]
    [DataRow("ExportXml")]
    public void ExcludedVariationIsAbsentFromExportGraph(string queryName)
    {
        var graph = new Graph();
        var asset = new UriNode(new Uri("http://example.com/asset"));
        var original = new UriNode(new Uri("http://example.com/original"));
        var redacted = new UriNode(new Uri("http://example.com/redacted"));
        var duplicate = new UriNode(new Uri("http://example.com/duplicate"));
        graph.Assert(asset, Vocabulary.AssetReference, new LiteralNode("LEV/2/CCLF/Z"));
        graph.Assert(asset, Vocabulary.AssetDriId, new LiteralNode("asset-id"));
        graph.Assert(asset, Vocabulary.AssetHasSubset, new UriNode(new Uri("http://example.com/subset")));
        foreach (var variation in new[] { original, redacted, duplicate })
        {
            graph.Assert(asset, Vocabulary.AssetHasVariation, variation);
            graph.Assert(variation, Vocabulary.VariationDriId, new LiteralNode(variation.Uri.ToString()));
        }
        graph.Assert(asset, Vocabulary.AssetHasExcludedVariation, duplicate);

        using var stream = typeof(RecordRetrieval).Assembly.GetManifestResourceStream($"Exporter.Sparql.{queryName}.sparql")!;
        using var reader = new StreamReader(stream);
        var sparql = reader.ReadToEnd().Replace("@id", $"<{asset.Uri}>");
        var query = new SparqlQueryParser().ParseFromString(sparql);
        var result = (IGraph)new LeviathanQueryProcessor(new InMemoryDataset(graph)).ProcessQuery(query);

        result.GetTriplesWithSubjectPredicate(asset, Vocabulary.AssetHasVariation)
            .Select(t => t.Object).Should().BeEquivalentTo([original, redacted]);
    }

    [TestMethod]
    public void MigrationQueryRetrievesSequencesAndExclusionsForRepeatRuns()
    {
        var graph = new Graph();
        var asset = new UriNode(new Uri("http://example.com/asset"));
        var redacted = new UriNode(new Uri("http://example.com/redacted"));
        var duplicate = new UriNode(new Uri("http://example.com/duplicate"));
        graph.Assert(asset, Vocabulary.AssetDriId, new LiteralNode("asset-id"));
        graph.Assert(asset, Vocabulary.AssetHasVariation, redacted);
        graph.Assert(redacted, Vocabulary.RedactedVariationSequence, new LongNode(1));
        graph.Assert(asset, Vocabulary.AssetHasExcludedVariation, duplicate);

        using var stream = typeof(AssetDeliverableUnitIngest).Assembly.GetManifestResourceStream("Staging.Sparql.AssetDeliverableUnitGraph.sparql")!;
        using var reader = new StreamReader(stream);
        var query = new SparqlQueryParser().ParseFromString(reader.ReadToEnd().Replace("@id", "\"asset-id\""));
        var result = (IGraph)new LeviathanQueryProcessor(new InMemoryDataset(graph)).ProcessQuery(query);

        result.ContainsTriple(new Triple(asset, Vocabulary.AssetHasExcludedVariation, duplicate)).Should().BeTrue();
        result.ContainsTriple(new Triple(asset, Vocabulary.AssetHasVariation, redacted)).Should().BeTrue();
        result.GetTriplesWithSubjectPredicate(redacted, Vocabulary.RedactedVariationSequence)
            .Select(t => ((ILiteralNode)t.Object).Value).Should().Equal("1");
    }

    [TestMethod]
    public async Task OriginalAndRedactionProduceSeparateRecordsWithoutDuplicate()
    {
        var graph = new Graph();
        var asset = new UriNode(new Uri("http://example.com/asset"));
        var original = new UriNode(new Uri("http://example.com/original"));
        var redacted = new UriNode(new Uri("http://example.com/redacted"));
        var duplicate = new UriNode(new Uri("http://example.com/duplicate"));
        graph.Assert(asset, Vocabulary.AssetReference, new LiteralNode("LEV/2/CCLF/Z"));
        graph.Assert(asset, Vocabulary.AssetDriId, new LiteralNode("5b8030d9-c259-4306-a935-2406920cf27b"));
        graph.Assert(asset, Vocabulary.AssetHasSubset, new UriNode(new Uri("http://example.com/subset")));
        foreach (var variation in new[] { original, redacted, duplicate })
        {
            graph.Assert(asset, Vocabulary.AssetHasVariation, variation);
            graph.Assert(variation, Vocabulary.VariationDriId, new LiteralNode(variation.Uri.ToString()));
            graph.Assert(variation, Vocabulary.VariationName, new LiteralNode(variation.Uri.Segments.Last() + ".pdf"));
            graph.Assert(variation, Vocabulary.VariationSizeBytes, new LongNode(100));
            var checksum = new UriNode(new Uri(variation.Uri + "/checksum"));
            graph.Assert(variation, Vocabulary.VariationHasVariationDataIntegrityCalculation, checksum);
            graph.Assert(checksum, Vocabulary.Checksum, new LiteralNode("abc"));
        }
        graph.Assert(redacted, Vocabulary.RedactedVariationSequence, new LongNode(1));
        graph.Assert(asset, Vocabulary.AssetHasExcludedVariation, duplicate);

        using var stream = typeof(RecordRetrieval).Assembly.GetManifestResourceStream("Exporter.Sparql.ExportJson.sparql")!;
        using var reader = new StreamReader(stream);
        var query = new SparqlQueryParser().ParseFromString(reader.ReadToEnd().Replace("@id", $"<{asset.Uri}>"));
        var result = (IGraph)new LeviathanQueryProcessor(new InMemoryDataset(graph)).ProcessQuery(query);
        var client = new Mock<IExportSparqlClient>();
        client.Setup(c => c.GetGraphAsync(It.IsAny<string>(), It.IsAny<object>(), CancellationToken.None)).ReturnsAsync(result);
        var retrieval = new RecordRetrieval(NullLogger<RecordRetrieval>.Instance, client.Object);

        var records = (await retrieval.GetRecordAsync(asset, CancellationToken.None)).ToList();
        records.Select(r => r.Reference).Should().BeEquivalentTo(["LEV 2/CCLF/Z", "LEV 2/CCLF/Z/1"]);
        var originalRecord = records.Single(r => r.Reference == "LEV 2/CCLF/Z");
        var redactedRecord = records.Single(r => r.Reference == "LEV 2/CCLF/Z/1");
        originalRecord.DigitalFiles!.Select(f => f.FileName).Should().Equal("original.pdf");
        redactedRecord.DigitalFiles!.Select(f => f.FileName).Should().Equal("redacted.pdf");
        originalRecord.Relationships.Should().Contain(r => r.Relationship == RecordOutput.RelationshipType.HasRedaction && r.Reference == "LEV 2/CCLF/Z/1");
        redactedRecord.Relationships.Should().Contain(r => r.Relationship == RecordOutput.RelationshipType.RedactionOf && r.Reference == "LEV 2/CCLF/Z");
    }
}
