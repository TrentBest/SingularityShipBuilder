using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyWorkCellGeometryPreflightTests
{
    private static AssemblyDesign Design() =>
        AssemblyDesign.Create(
            "Geometry preflight fixture",
            AssemblyDesignKind.OrbitalStation,
            "station",
            [
                new("station", "Station", "station", null, "station.frame",
                    AssemblyModuleStatus.Defined),
                new("ring", "Habitat ring", "habitat-ring", "station", "ring.frame",
                    AssemblyModuleStatus.Defined)
            ],
            [
                new("station.mount", "station", "mount", "structural-mount", "station.frame"),
                new("ring.mount", "ring", "mount", "structural-mount", "ring.frame")
            ]);

    private static AssemblyGeometrySet Geometry(AssemblyDesign design, params string[] moduleIds) =>
        new(design.Id, design.Revision, 1,
            moduleIds.Select(moduleId => (AssemblyGeometryDefinition)new AssemblyBoxGeometry(
                $"geometry.{moduleId}", moduleId,
                moduleId == "station" ? "station.frame" : "ring.frame",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 2, 2, 2)).ToArray());

    [Fact]
    public void ReportsReadyWhenBothInterfaceModulesHaveValidGeometry()
    {
        var design = Design();
        var operation = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);

        var result = AssemblyWorkCellGeometryPreflight.Evaluate(
            operation, design, Geometry(design, "station", "ring"));

        Assert.True(result.IsReady);
        Assert.Empty(result.MissingGeometryModuleIds);
        Assert.Empty(result.InvalidGeometryIssueCodes);
        Assert.Equal(design.Revision, result.AssemblyRevision);
        Assert.Equal(1, result.GeometryRevision);
    }

    [Fact]
    public void ReportsMissingGeometryForUnrepresentedInterfaceModule()
    {
        var design = Design();
        var operation = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);

        var result = AssemblyWorkCellGeometryPreflight.Evaluate(
            operation, design, Geometry(design, "station"));

        Assert.False(result.IsReady);
        Assert.Equal(["ring"], result.MissingGeometryModuleIds);
    }

    [Fact]
    public void RejectsStaleAssemblyAndInvalidGeometrySnapshot()
    {
        var design = Design();
        var operation = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);
        var staleGeometry = Geometry(design, "station", "ring") with
        {
            AssemblyRevision = design.Revision - 1
        };

        var result = AssemblyWorkCellGeometryPreflight.Evaluate(
            operation, design, staleGeometry);

        Assert.False(result.IsReady);
        Assert.Contains("assembly.geometry.revision.mismatch",
            result.InvalidGeometryIssueCodes);
    }
}
