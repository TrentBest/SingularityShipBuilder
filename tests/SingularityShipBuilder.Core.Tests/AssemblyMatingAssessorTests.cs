using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyMatingAssessorTests
{
    private static AssemblyDesign Design() =>
        AssemblyDesign.Create("Mating fixture", AssemblyDesignKind.Vessel, "hull",
            [
                new("hull", "Hull", "hull", null, "hull.frame", AssemblyModuleStatus.Defined),
                new("engine", "Engine", "engine", "hull", "engine.frame", AssemblyModuleStatus.Defined)
            ],
            [
                new("hull.mount", "hull", "mount", "hardpoint", "hull.frame"),
                new("engine.mount", "engine", "mount", "hardpoint", "engine.frame")
            ],
            placements:
            [
                new("engine", "hull.frame", 0.01, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);

    private static AssemblyInterfaceAnchorResolution Resolve(AssemblyDesign design)
    {
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
            [
                new("hull.mount", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified),
                new("engine.mount", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);
        return AssemblyInterfaceAnchorResolver.Resolve(design, anchors);
    }

    [Fact]
    public void ReportsDatumDeviationAgainstExplicitCriteria()
    {
        var design = Design();
        var resolution = Resolve(design);

        var result = AssemblyMatingAssessor.Assess(design, resolution,
            "hull.mount", "engine.mount",
            new AssemblyMatingCriteria(0.02, 0.01));

        Assert.True(result.IsEvaluable);
        Assert.Equal(0.01, result.PositionDeviationMetres, 8);
        Assert.Equal(0, result.OrientationDeviationRadians, 8);
        Assert.True(result.InterfaceTypesMatch);
        Assert.True(result.IsWithinCriteria);
    }

    [Fact]
    public void RejectsDatumDeviationOutsideExplicitPositionTolerance()
    {
        var design = Design();
        var result = AssemblyMatingAssessor.Assess(design, Resolve(design),
            "hull.mount", "engine.mount",
            new AssemblyMatingCriteria(0.005, 0.01));

        Assert.True(result.IsEvaluable);
        Assert.False(result.WithinPositionTolerance);
        Assert.False(result.IsWithinCriteria);
    }

    [Fact]
    public void RejectsStaleAssemblyAndInvalidToleranceInputs()
    {
        var design = Design();
        var resolution = Resolve(design);
        var revised = design.Revise(design.Modules, design.Interfaces,
            design.Attachments, design.Sources);

        var result = AssemblyMatingAssessor.Assess(revised, resolution,
            "hull.mount", "engine.mount",
            new AssemblyMatingCriteria(-1, double.NaN));

        Assert.False(result.IsEvaluable);
        Assert.Contains("assembly.mating.assembly-pin.stale", result.IssueCodes);
        Assert.Contains("assembly.mating.position-tolerance.invalid", result.IssueCodes);
        Assert.Contains("assembly.mating.orientation-tolerance.invalid", result.IssueCodes);
    }

    [Fact]
    public void ReportsInterfaceTypeMismatch()
    {
        var design = Design();
        var revised = AssemblyDesign.Create("Mating mismatch fixture",
            AssemblyDesignKind.Vessel, "hull", design.Modules,
            [
                new("hull.mount", "hull", "mount", "hardpoint", "hull.frame"),
                new("engine.mount", "engine", "mount", "power-feed", "engine.frame")
            ],
            placements: design.Placements);
        var anchors = new AssemblyInterfaceAnchorSet(revised.Id, revised.Revision, 1,
            [
                new("hull.mount", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified),
                new("engine.mount", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);
        var resolution = AssemblyInterfaceAnchorResolver.Resolve(revised, anchors);

        var result = AssemblyMatingAssessor.Assess(revised, resolution,
            "hull.mount", "engine.mount",
            new AssemblyMatingCriteria(0.02, 0.01));

        Assert.False(result.InterfaceTypesMatch);
        Assert.False(result.IsWithinCriteria);
        Assert.Contains("assembly.mating.interface-type.mismatch", result.IssueCodes);
    }
}
