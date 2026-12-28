using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyGeometryResolverTests
{
    private static AssemblyDesign Design(params AssemblyPlacement[] placements) =>
        AssemblyDesign.Create("Resolver vessel", AssemblyDesignKind.Vessel, "hull",
            [
                new("hull", "Hull", "hull", null, "hull.local", AssemblyModuleStatus.Defined),
                new("engine", "Engine", "propulsion", "hull", "engine.local", AssemblyModuleStatus.Defined),
                new("sensor", "Sensor", "sensor", "engine", "sensor.local", AssemblyModuleStatus.Defined)
            ], placements: placements);

    private static AssemblyPlacement Placement(string moduleId, string parentFrame,
        double x, double y, double z, double qz = 0, double qw = 1,
        AssemblyLengthUnit unit = AssemblyLengthUnit.Metre) =>
        new(moduleId, parentFrame, x, y, z, 0, 0, qz, qw, unit,
            AssemblyEvidence.UserSpecified);

    [Fact]
    public void ResolvesMillimetreTranslationAndRotatesModuleLocalGeometryIntoRoot()
    {
        var half = Math.Sqrt(0.5);
        var design = Design(Placement("engine", "hull.local", 1000, 0, 0,
            half, half, AssemblyLengthUnit.Millimetre));
        var geometry = new AssemblyGeometrySet(design.Id, design.Revision, 3,
            [
                new AssemblyBoxGeometry("engine.box", "engine", "engine.local",
                    1, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                    AssemblyEvidence.UserSpecified, 2, 2, 2)
            ]);

        var result = AssemblyGeometryResolver.Resolve(design, geometry);

        Assert.True(result.IsComplete);
        var resolved = Assert.Single(result.Resolved);
        Assert.Equal(1d, resolved.CenterXMetres, 8);
        Assert.Equal(1d, resolved.CenterYMetres, 8);
        Assert.Equal(0d, resolved.CenterZMetres, 8);
        Assert.Equal(half, Math.Abs(resolved.RotationZ), 8);
        Assert.Equal(half, Math.Abs(resolved.RotationW), 8);
    }

    [Fact]
    public void ComposesNestedPlacementChainsInParentThenChildOrder()
    {
        var design = Design(
            Placement("engine", "hull.local", 2, 0, 0),
            Placement("sensor", "engine.local", 0, 3, 0));
        var geometry = new AssemblyGeometrySet(design.Id, design.Revision, 1,
            [
                new AssemblySphereGeometry("sensor.ball", "sensor", "sensor.local",
                    0, 0, 4, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                    AssemblyEvidence.UserSpecified, 0.5)
            ]);

        var result = AssemblyGeometryResolver.Resolve(design, geometry);

        Assert.True(result.IsComplete);
        var resolved = Assert.Single(result.Resolved);
        Assert.Equal(2d, resolved.CenterXMetres, 8);
        Assert.Equal(3d, resolved.CenterYMetres, 8);
        Assert.Equal(4d, resolved.CenterZMetres, 8);
    }

    [Fact]
    public void LeavesGeometryUnresolvedWhenAnyAncestorPlacementIsMissing()
    {
        var design = Design(Placement("sensor", "engine.local", 0, 0, 0));
        var geometry = new AssemblyGeometrySet(design.Id, design.Revision, 1,
            [
                new AssemblySphereGeometry("sensor.ball", "sensor", "sensor.local",
                    0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                    AssemblyEvidence.UserSpecified, 0.5)
            ]);

        var result = AssemblyGeometryResolver.Resolve(design, geometry);

        Assert.Empty(result.Resolved);
        Assert.Equal(["sensor"], result.UnresolvedModuleIds);
        Assert.False(result.IsComplete);
    }

    [Fact]
    public void RejectsStaleGeometrySnapshotAndDoesNotPresentItAsComplete()
    {
        var design = Design(Placement("engine", "hull.local", 0, 0, 0));
        var geometry = new AssemblyGeometrySet(design.Id, design.Revision - 1, 1,
            [
                new AssemblyBoxGeometry("engine.box", "engine", "engine.local",
                    0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                    AssemblyEvidence.UserSpecified, 1, 1, 1)
            ]);

        var result = AssemblyGeometryResolver.Resolve(design, geometry);

        Assert.Contains("assembly.geometry.revision.mismatch", result.IssueCodes);
        Assert.False(result.IsComplete);
    }
}
