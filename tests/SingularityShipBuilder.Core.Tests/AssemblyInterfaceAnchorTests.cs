using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyInterfaceAnchorTests
{
    private static AssemblyDesign Design() =>
        AssemblyDesign.Create("Anchor fixture", AssemblyDesignKind.Vessel, "hull",
            [
                new("hull", "Hull", "hull", null, "hull.frame", AssemblyModuleStatus.Defined),
                new("engine", "Engine", "engine", "hull", "engine.frame", AssemblyModuleStatus.Defined)
            ],
            [
                new("hull.mount", "hull", "mount", "hardpoint", "hull.frame"),
                new("engine.mount", "engine", "mount", "hardpoint", "engine.frame")
            ]);

    private static AssemblyInterfaceAnchor Anchor(string id, double x = 0) =>
        new(id, x, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
            AssemblyEvidence.UserSpecified);

    [Fact]
    public void AcceptsDistinctAnchorsPinnedToExactAssemblyRevision()
    {
        var design = Design();
        var set = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
            [Anchor("hull.mount", 1.25), Anchor("engine.mount", -0.5)]);

        var result = AssemblyInterfaceAnchorValidator.Validate(design, set);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RejectsStaleRevisionUnknownInterfaceAndDuplicateAnchor()
    {
        var design = Design();
        var set = new AssemblyInterfaceAnchorSet(design.Id, design.Revision - 1, 1,
            [Anchor("hull.mount"), Anchor("hull.mount"), Anchor("missing")]);

        var result = AssemblyInterfaceAnchorValidator.Validate(design, set);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.revision.mismatch");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.id.invalid");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.interface.unresolved");
    }

    [Fact]
    public void RejectsNonFinitePositionNonUnitQuaternionAndUnpinnedImportedEvidence()
    {
        var design = Design();
        var set = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
            [
                Anchor("hull.mount", double.NaN) with { RotationW = 2 },
                Anchor("engine.mount") with
                {
                    Evidence = AssemblyEvidence.Imported,
                    EvidenceReference = " "
                }
            ]);

        var result = AssemblyInterfaceAnchorValidator.Validate(design, set);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.position.invalid");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.orientation.invalid");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.interface-anchor.provenance.invalid");
    }
}
