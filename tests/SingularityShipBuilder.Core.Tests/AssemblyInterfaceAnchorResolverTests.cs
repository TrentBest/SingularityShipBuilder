using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyInterfaceAnchorResolverTests
{
    private static AssemblyDesign Design(params AssemblyPlacement[] placements) =>
        AssemblyDesign.Create("Anchor resolver fixture", AssemblyDesignKind.Vessel, "hull",
            [
                new("hull", "Hull", "hull", null, "hull.frame", AssemblyModuleStatus.Defined),
                new("engine", "Engine", "engine", "hull", "engine.frame", AssemblyModuleStatus.Defined),
                new("sensor", "Sensor", "sensor", "engine", "sensor.frame", AssemblyModuleStatus.Defined)
            ],
            [
                new("hull.mount", "hull", "mount", "hardpoint", "hull.frame"),
                new("engine.mount", "engine", "mount", "hardpoint", "engine.frame"),
                new("sensor.mount", "sensor", "mount", "hardpoint", "sensor.frame")
            ],
            placements: placements);

    private static AssemblyPlacement Placement(string moduleId, string parentFrame,
        double x, double y, double z, double qz = 0, double qw = 1,
        AssemblyLengthUnit unit = AssemblyLengthUnit.Metre) =>
        new(moduleId, parentFrame, x, y, z, 0, 0, qz, qw, unit,
            AssemblyEvidence.UserSpecified);

    private static AssemblyInterfaceAnchor Anchor(string id,
        double x = 0, double y = 0, double z = 0,
        double qz = 0, double qw = 1,
        AssemblyLengthUnit unit = AssemblyLengthUnit.Metre) =>
        new(id, x, y, z, 0, 0, qz, qw, unit, AssemblyEvidence.UserSpecified);

    [Fact]
    public void ResolvesInterfacePositionAndOrientationThroughModuleTransform()
    {
        var half = Math.Sqrt(0.5);
        var design = Design(Placement("engine", "hull.frame", 1, 0, 0, half, half));
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 4,
            [Anchor("engine.mount", 1, 0, 0)]);

        var result = AssemblyInterfaceAnchorResolver.Resolve(design, anchors);

        Assert.True(result.IsComplete);
        var resolved = Assert.Single(result.Resolved);
        Assert.Equal(1d, resolved.XMetres, 8);
        Assert.Equal(1d, resolved.YMetres, 8);
        Assert.Equal(0d, resolved.ZMetres, 8);
        Assert.Equal(half, Math.Abs(resolved.RotationZ), 8);
        Assert.Equal(half, Math.Abs(resolved.RotationW), 8);
    }

    [Fact]
    public void ConvertsMillimetreAnchorPositionToRootMetres()
    {
        var design = Design(Placement("engine", "hull.frame", 2, 0, 0));
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
            [Anchor("engine.mount", 250, 0, 0, unit: AssemblyLengthUnit.Millimetre)]);

        var result = AssemblyInterfaceAnchorResolver.Resolve(design, anchors);

        Assert.True(result.IsComplete);
        var resolved = Assert.Single(result.Resolved);
        Assert.Equal(2.25d, resolved.XMetres, 8);
    }

    [Fact]
    public void DoesNotInventPoseWhenAnAncestorPlacementIsMissing()
    {
        var design = Design(Placement("sensor", "engine.frame", 0, 0, 0));
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
            [Anchor("sensor.mount")]);

        var result = AssemblyInterfaceAnchorResolver.Resolve(design, anchors);

        Assert.Empty(result.Resolved);
        Assert.Equal(["sensor.mount"], result.UnresolvedInterfaceIds);
        Assert.Contains("assembly.interface-anchor.pose.unresolved", result.IssueCodes);
        Assert.False(result.IsComplete);
    }

    [Fact]
    public void StaleAnchorRevisionCannotBeReportedAsComplete()
    {
        var design = Design(Placement("engine", "hull.frame", 0, 0, 0));
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision - 1, 1,
            [Anchor("engine.mount")]);

        var result = AssemblyInterfaceAnchorResolver.Resolve(design, anchors);

        Assert.Contains("assembly.interface-anchor.revision.mismatch", result.IssueCodes);
        Assert.False(result.IsComplete);
    }
}
