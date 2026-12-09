using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralSectionDefinitionTests
{
    [Fact]
    public void SourcedSectionWithExplicitGeometricPropertiesIsAccepted()
    {
        var section = new StructuralSectionDefinition(
            "catalogue:i-beam-200",
            "I-beam 200",
            4,
            0.0042m,
            0.000031m,
            0.000004m,
            0.0000002m,
            StructuralSectionEvidence.Imported,
            "catalogue:vendor-a:revision-12");

        var result = StructuralSectionValidator.Validate(section);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingPropertiesAndProvenanceAreReported()
    {
        var section = new StructuralSectionDefinition(
            "", "", 0, 0m, 0m, -1m, 0m,
            StructuralSectionEvidence.Derived);

        var result = StructuralSectionValidator.Validate(section);

        Assert.Contains(result.Issues, x => x.Code == "structure.section.identity.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.section.revision.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.section.area.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.section.second-moment.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.section.torsion.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.section.provenance.missing");
    }

    [Fact]
    public void AssumedSectionDoesNotPretendToHaveAnExternalSource()
    {
        var section = new StructuralSectionDefinition(
            "study:plate-01", "Illustrative plate", 1,
            0.001m, 0.0000001m, 0.0000001m, 0.0000001m,
            StructuralSectionEvidence.Assumed);

        Assert.True(StructuralSectionValidator.Validate(section).IsValid);
    }
}
