using Api;
using Rdf;
using System.Text;
using System.Xml.Linq;
using VDS.RDF;
using VDS.RDF.Nodes;

namespace Exporter;

internal static class RecordMapper
{
    public static RecordOutput Map(IGraph asset, List<IUriNode> variations,
        long? redactedPresentationSequence, bool? isRedacted)
    {
        var assetDriId = (asset.GetSingleText(Vocabulary.Wo409SubsetDriId) ?? asset.GetSingleText(Vocabulary.AssetDriId))!;
        var assetReference = asset.GetSingleText(Vocabulary.AssetReference)!;
        var assetName = asset.GetSingleText(Vocabulary.AssetName);
        var assetAlternativeName = asset.GetSingleText(Vocabulary.AssetAlternativeName);
        var assetPastReference = asset.GetSingleText(Vocabulary.AssetPastReference);
        var assetPreviousReference = asset.GetSingleText(Vocabulary.AssetPreviousReference);
        var assetDescription = asset.GetSingleText(Vocabulary.AssetDescription);
        var assetSummary = asset.GetSingleText(Vocabulary.AssetSummary);
        var assetTag = asset.GetSingleText(Vocabulary.AssetTag);
        var consignmentTdrReference = asset.GetSingleText(Vocabulary.ConsignmentTdrReference);
        var fileTdrReference = asset.GetSingleText(Vocabulary.FileTdrReference);
        var parentTdrReference = asset.GetSingleText(Vocabulary.ParentTdrReference);
        var assetTdrId = asset.GetSingleText(Vocabulary.AssetTdrId);
        var batchDriId = asset.GetSingleText(Vocabulary.BatchDriId);
        var assetSourceInternalName = asset.GetSingleText(Vocabulary.AssetSourceInternalName);
        var assetConnectedAssetNote = asset.GetSingleText(Vocabulary.AssetConnectedAssetNote);
        var assetModifiedAt = asset.GetSingleDate(Vocabulary.AssetModifiedAt);
        var assetAlternativeModifiedAt = asset.GetSingleDate(Vocabulary.AssetAlternativeModifiedAt);
        var assetHasAlternativeModifiedDateStart = YmdMapper.GetTextDate(asset, Vocabulary.AssetHasAlternativeModifiedDateStart);
        var assetHasAlternativeModifiedDateEnd = YmdMapper.GetTextDate(asset, Vocabulary.AssetHasAlternativeModifiedDateEnd);
        var assetAlternativeModifiedAtNote = asset.GetSingleText(Vocabulary.AssetAlternativeModifiedAtNote);
        var assetPhysicalDescription = asset.GetSingleText(Vocabulary.AssetPhysicalDescription);
        var paperNumber = asset.GetSingleText(Vocabulary.PaperNumber);
        var poorLawUnionNumber = asset.GetSingleText(Vocabulary.PoorLawUnionNumber);
        var assetUsageRestrictionDescription = asset.GetSingleText(Vocabulary.AssetUsageRestrictionDescription);
        var assetHasUkGovernmentWebArchive = asset.GetSingleUriNode(Vocabulary.AssetHasUkGovernmentWebArchive)?.Uri;
        var legalStatus = asset.GetSingleUriNode(Vocabulary.AssetHasLegalStatus)?.Uri;
        var assetTagType = asset.GetSingleUriNode(Vocabulary.AssetHasAssetTagType)?.Uri;
        var filmProductionCompanyName = asset.GetSingleText(Vocabulary.FilmProductionCompanyName);
        var filmTitle = asset.GetSingleText(Vocabulary.FilmTitle);
        var filmDuration = asset.GetSingleLiteral(Vocabulary.FilmDuration)?.AsValuedNode().AsTimeSpan();
        var evidenceProviderName = asset.GetSingleTransitiveLiteral(Vocabulary.InquiryAssetHasEvidenceProvider, Vocabulary.InquiryEvidenceProviderName)?.Value;
        var investigationNames = asset.GetLiteralNodes(Vocabulary.InquiryInvestigationName).Select(t => t.Value);
        var inquiryHearingDate = asset.GetSingleDate(Vocabulary.InquiryHearingDate);
        var inquirySessionDescription = asset.GetSingleText(Vocabulary.InquirySessionDescription);
        var courtSessionDescription = asset.GetSingleText(Vocabulary.CourtSessionDescription);
        var courtSessionDate = asset.GetSingleDate(Vocabulary.CourtSessionDate);
        var sealOwnerName = asset.GetSingleText(Vocabulary.SealOwnerName);
        var sealColour = asset.GetSingleText(Vocabulary.SealColour);
        var emailAttachmentReference = asset.GetSingleText(Vocabulary.EmailAttachmentReference);
        var imageSequenceStart = asset.GetSingleNumber(Vocabulary.ImageSequenceStart);
        var imageSequenceEnd = asset.GetSingleNumber(Vocabulary.ImageSequenceEnd);
        var languageName = asset.GetSingleTransitiveLiteral(Vocabulary.AssetHasLanguage, Vocabulary.LanguageName)?.Value;
        var sealCategoryName = asset.GetSingleTransitiveLiteral(Vocabulary.SealAssetHasSealCategory, Vocabulary.SealCategoryName)?.Value;
        var geographicalPlaceName = asset.GetSingleTransitiveLiteral(Vocabulary.AssetHasAssociatedGeographicalPlace, Vocabulary.GeographicalPlaceName)?.Value;

        var sealAssetHasStartDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasStartDate);
        var sealAssetHasEndDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasEndDate);
        var sealAssetHasObverseStartDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasObverseStartDate);
        var sealAssetHasObverseEndDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasObverseEndDate);
        var sealAssetHasReverseStartDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasReverseStartDate);
        var sealAssetHasReverseEndDate = YmdMapper.GetTextDate(asset, Vocabulary.SealAssetHasReverseEndDate);
        var dimensionVerbatim = asset.GetSingleText(Vocabulary.DimensionVerbatim);
        var assetHasDimension = DimensionMapper.GetDimension(asset, Vocabulary.MeasurableAssetHasDimension);
        var sealAssetHasObverseDimension = DimensionMapper.GetDimension(asset, Vocabulary.SealAssetHasObverseDimension);
        var sealAssetHasReverseDimension = DimensionMapper.GetDimension(asset, Vocabulary.SealAssetHasReverseDimension);
        var inquiryAppearances = InquiryAppearanceMapper.GetInquiryAppearances(asset);
        var courtCases = CourtCaseMapper.GetCourtCases(asset);
        var retentionFormalBodyName = FormalBodyNameMapper.GetBodyName(asset, Vocabulary.AssetHasRetention, Vocabulary.RetentionHasFormalBody);
        var creationFormalBodyName = FormalBodyNameMapper.GetBodyName(asset, Vocabulary.AssetHasCreation, Vocabulary.CreationHasFormalBody);
        var transferFormalBodyName = FormalBodyNameMapper.GetBodyName(asset, Vocabulary.AssetHasTransfer, Vocabulary.TransferHasFormalBody);
        var changes = ChangeMapper.GetAllChanges(asset, variations);
        var files = VariationMapper.GetVariations(asset, variations);
        var location = LocationMapper.GetLocation(asset);
        var hasSameLocation = location.Original.Equals(location.SensitiveName);
        var sr = SensitivityReviewMapper.Get(asset, variations, hasSameLocation);
        var copyrightTitles = CopyrightMapper.GetCopyrights(asset);
        var relationships = RelationMapper.GetRelations(asset, assetReference, redactedPresentationSequence, isRedacted);
        var recordId = GetRecordId(asset, variations)!;
        var person = PersonMapper.GetFromAsset(asset);
        var people = PersonMapper.GetFromSubset(asset);
        var coveringDate = CoveringDateMapper.GetDate(asset, inquiryHearingDate, assetAlternativeModifiedAt,
            assetHasAlternativeModifiedDateStart, assetHasAlternativeModifiedDateEnd, assetModifiedAt);
        var variation = variations.FirstOrDefault()!;
        var variationAlternativeName = asset.GetSingleText(variation, Vocabulary.VariationAlternativeName);
        var variationNote = asset.GetSingleText(variation, Vocabulary.VariationNote);
        var variationPhysicalConditionDescription = asset.GetSingleText(variation, Vocabulary.VariationPhysicalConditionDescription);
        var variationReferenceGoogleId = asset.GetSingleText(variation, Vocabulary.VariationReferenceGoogleId);
        var variationReferenceParentGoogleId = asset.GetSingleText(variation, Vocabulary.VariationReferenceParentGoogleId);
        var datedNote = asset.GetSingleUriNode(variation, Vocabulary.VariationHasDatedNote);
        string? archivistNote = null;
        string? archivistNoteDate = null;
        if (datedNote is not null)
        {
            archivistNote = asset.GetSingleText(datedNote, Vocabulary.ArchivistNote);
            var noteDate = asset.GetSingleLiteral(datedNote, Vocabulary.ArchivistNoteAt);
            if (noteDate is not null)
            {
                archivistNoteDate = noteDate.AsValuedNode().AsDateTimeOffset().ToString("O");
            }
            else
            {
                archivistNoteDate = YmdMapper.GetTextDate(asset, datedNote, Vocabulary.DatedNoteHasDate);
            }
        }
        if (redactedPresentationSequence is not null)
        {
            var variationModifiedAt = asset.GetSingleDate(variation, Vocabulary.VariationModifiedAt);
            assetModifiedAt = variationModifiedAt ?? assetModifiedAt;
        }

        return new()
        {
            RecordId = recordId,
            IaId = BuildIaId(redactedPresentationSequence, assetDriId),
            Reference = ReferenceBuilder.Build(redactedPresentationSequence, assetReference),
            Title = assetName,
            TranslatedTitle = assetAlternativeName,
            PublicTitle = sr.SensitiveName ?? assetName,
            CuratedTitle = variationAlternativeName,
            Description = assetDescription,
            PublicDescription = sr.SensitiveDescription ?? assetDescription,
            FormerReferenceTna = assetPastReference,
            FormerReferenceDepartment = assetPreviousReference,
            Summary = assetSummary,
            Tag = assetTag,
            Arrangement = string.IsNullOrWhiteSpace(location.Original) ? null : location.Original,
            PublicArrangement = string.IsNullOrWhiteSpace(location.SensitiveName) ? null : location.SensitiveName,
            TdrConsignmentId = consignmentTdrReference,
            TdrFileReference = fileTdrReference,
            TdrParentReference = parentTdrReference,
            TdrUuid = assetTdrId,
            DriBatchReference = batchDriId,
            SourceInternalName = assetSourceInternalName,
            ConnectedAssetNote = assetConnectedAssetNote,
            PhysicalDescription = assetPhysicalDescription,
            PaperNumber = paperNumber,
            PoorLawUnionNumber = poorLawUnionNumber,
            UsageRestrictionDescription = assetUsageRestrictionDescription,
            UkGovernmentWebArchive = assetHasUkGovernmentWebArchive,
            LegalStatus = legalStatus?.Segments.LastOrDefault(),
            RecordType = assetTagType?.Segments.LastOrDefault()?.Replace("Asset", string.Empty),
            Language = languageName,
            CopyrightHolders = copyrightTitles,
            HeldBy = isRedacted == true && HasRetainedOriginal(asset) ? GetFileHeldBy(asset, variation) : retentionFormalBodyName,
            CreatedBy = creationFormalBodyName,
            TransferredBy = transferFormalBodyName,
            DateLastModified = assetModifiedAt,
            CuratedModifiedAt = assetAlternativeModifiedAt,
            CuratedDateStart = assetHasAlternativeModifiedDateStart,
            CuratedDateEnd = assetHasAlternativeModifiedDateEnd,
            CuratedModifiedAtNote = assetAlternativeModifiedAtNote,
            GeographicalPlace = geographicalPlaceName,
            CoveringDateStart = coveringDate.FullStart,
            CoveringDateEnd = coveringDate.FullEnd,
            ProvidedCoveringDateStart = coveringDate.Start,
            ProvidedCoveringDateEnd = coveringDate.End,
            ProvidedCoveringDateText = coveringDate.IsTextExported() ? coveringDate.Text : null,
            FilmProductionCompanyName = filmProductionCompanyName,
            FilmTitle = filmTitle,
            FilmDuration = filmDuration,
            EvidenceProvider = evidenceProviderName,
            Investigations = investigationNames.Any() ? investigationNames : null,
            InquiryHearingDate = ToDate(inquiryHearingDate),
            InquirySessionDescription = inquirySessionDescription,
            InquiryAppearances = inquiryAppearances,
            CourtSession = courtSessionDescription,
            CourtSessionDate = ToDate(courtSessionDate),
            CourtCases = courtCases,
            SealOwnerName = sealOwnerName,
            SealColour = sealColour,
            EmailAttachmentReference = emailAttachmentReference,
            SealCategory = sealCategoryName,
            ImageSequenceEnd = imageSequenceStart,
            ImageSequenceStart = imageSequenceEnd,
            DimensionText = dimensionVerbatim,
            DimensionMm = assetHasDimension,
            ObverseDimensionMm = sealAssetHasObverseDimension,
            ReverseDimensionMm = sealAssetHasReverseDimension,
            SealStartDate = sealAssetHasStartDate,
            SealEndDate = sealAssetHasEndDate,
            SealObverseStartDate = sealAssetHasObverseStartDate,
            SealObverseEndDate = sealAssetHasObverseEndDate,
            SealReverseStartDate = sealAssetHasReverseStartDate,
            SealReverseEndDate = sealAssetHasReverseEndDate,
            Address = person?.Address,
            BattalionName = person?.BattalionName,
            BirthAddress = person?.BirthAddress,
            DateOfBirth = person?.DateOfBirth,
            FamilyName = person?.FamilyName,
            FullName = person?.FullName,
            GivenName = person?.GivenName,
            IsVeteran = person?.IsVeteran,
            NationalRegistrationNumber = person?.NationalRegistrationNumber,
            NextOfKinName = person?.NextOfKinName,
            NextOfKinTypes = person?.NextOfKinTypes,
            SeamanServiceNumber = person?.SeamanServiceNumber,
            People = people,
            Note = variationNote,
            PhysicalConditionDescription = variationPhysicalConditionDescription,
            ReferenceGoogleId = variationReferenceGoogleId,
            ReferenceParentGoogleId = variationReferenceParentGoogleId,
            ArchivistNote = archivistNote,
            ArchivistNoteDate = archivistNoteDate,
            Sensitivity = sr,
            AuditTrail = changes,
            DigitalFileCount = files.Count,
            DigitalFiles = files.Count == 0 ? null : files,
            Relationships = relationships
        };
    }

    private static bool HasRetainedOriginal(IGraph graph) =>
        graph.GetUriNodes(Vocabulary.AssetHasVariation)
            .Where(v => graph.GetSingleLiteral(v, Vocabulary.RedactedVariationSequence) is null &&
                        graph.GetSingleLiteral(v, Vocabulary.PresentationVariationSequence) is null)
            .Any(v =>
            {
                var review = SensitivityReviewMapper.FindCurrentSensitivityReview(graph, [v]);
                var restriction = review is null ? null : graph.GetSingleUriNode(review, Vocabulary.SensitivityReviewHasSensitivityReviewRestriction);
                return restriction is not null && graph.GetSingleUriNode(restriction, Vocabulary.SensitivityReviewRestrictionHasRetentionRestriction) is not null;
            });

    private static string? GetFileHeldBy(IGraph graph, IUriNode variation)
    {
        var xml = graph.GetSingleText(variation, Vocabulary.VariationDriXml);
        if (xml is null)
        {
            return null;
        }
        var document = XDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(xml)));
        var value = document.Descendants(XName.Get("heldBy", "http://nationalarchives.gov.uk/metadata/tna#"))
            .Select(element => element.Value).SingleOrDefault();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? GetRecordId(IGraph graph, List<IUriNode> variations) =>
        variations.Select(v => graph.GetSingleText(v, Vocabulary.VariationDriManifestationId)).FirstOrDefault();

    private static string BuildIaId(long? redactedSequence, string assetDriId) =>
        redactedSequence is null ? Guid.Parse(assetDriId).ToString("N") : $"{Guid.Parse(assetDriId):N}_{redactedSequence}";

    internal static DateOnly? ToDate(DateTimeOffset? dt) => dt is null ? null : DateOnly.FromDateTime(dt.Value.Date);
}
