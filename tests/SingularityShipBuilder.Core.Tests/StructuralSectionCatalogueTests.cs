using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralSectionCatalogueTests
{
    private const string SectionId = "section:keel-01";
    private static readonly Guid DesignId = Guid.Parse("3b1b9e5e-88c0-4f25-a7d9-48fbde2a95d2");

    private static StructuralModel CreateModel() =>
        StructuralModel.Create(DesignId, 6,
            [
                new StructuralNode("bow", "Bow", new("vessel", 0m, 0m, 0m)),
                new StructuralNode("stern", "Stern", new("vessel", 8m, 0m, 0m))
            ],
            [new StructuralMember("keel", "Keel girder", StructuralMemberKind.Keel,
                "bow", "stern", SectionId, "physics:material:steel")]);

    private static StructuralSectionDefinition CreateSection(string id = SectionId) =>
        new(id, "Keel I-section", 3,
            0.0042m, 0.000031m, 0.000004m, 0.0000002m,
            StructuralSectionEvidence.Imported, "catalogue:vendor-a:revision-12");

    private static StructuralSectionCatalogue CreateCatalogue(
        StructuralModel model,
        params StructuralSectionDefinition[] sections) =>
        StructuralSectionCatalogue.Create(model, sections);

    [Fact]
    public void EveryMemberSectionReferenceResolvesAgainstPinnedCatalogue()
    {
        var model = CreateModel();
        var catalogue = CreateCatalogue(model, CreateSection());

        var result = StructuralSectionCatalogueValidator.Validate(model, catalogue);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UnresolvedMemberSectionReferenceIsReported()
    {
        var model = CreateModel();
        var catalogue = CreateCatalogue(model);

        var result = StructuralSectionCatalogueValidator.Validate(model, catalogue);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.section-catalogue.section.unresolved" &&
                     issue.MemberId == "keel");
    }

    [Fact]
    public void CatalogueMustTargetExactStructuralRevision()
    {
        var model = CreateModel();
        var catalogue = CreateCatalogue(model, CreateSection()) with { StructuralModelRevision = 2 };

        var result = StructuralSectionCatalogueValidator.Validate(model, catalogue);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.section-catalogue.structure.revision.mismatch");
    }

    [Fact]
    public void DuplicateSectionIdentitiesAreRejected()
    {
        var model = CreateModel();
        var catalogue = CreateCatalogue(model, CreateSection(), CreateSection());

        var result = StructuralSectionCatalogueValidator.Validate(model, catalogue);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.section-catalogue.section.duplicate");
    }

    [Fact]
    public void InvalidSectionPropertiesAreReportedEvenWhenNotReferenced()
    {
        var model = CreateModel();
        var invalid = CreateSection("section:unused") with { CrossSectionalAreaSquareMeters = 0m };
        var catalogue = CreateCatalogue(model, CreateSection(), invalid);

        var result = StructuralSectionCatalogueValidator.Validate(model, catalogue);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.section.area.invalid" &&
                     issue.SectionDefinitionId == "section:unused");
    }

    [Fact]
    public void CatalogueRevisionAdvancesWithoutChangingVesselOrModelIdentity()
    {
        var model = CreateModel();
        var original = CreateCatalogue(model, CreateSection());
        var revised = original.Revise([CreateSection() with { Revision = 4 }]);

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(model.VesselDesignId, revised.VesselDesignId);
        Assert.Equal(model.Revision, revised.StructuralModelRevision);
    }
}
