using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyGeometryTests
{
    private static AssemblyDesign Design() => AssemblyDesign.Create(
        "Test vessel", AssemblyDesignKind.Vessel, "hull",
        [
            new("hull", "Hull", "hull", null, "hull.local", AssemblyModuleStatus.Defined),
            new("engine", "Engine", "propulsion", "hull", "engine.local", AssemblyModuleStatus.Defined)
        ]);

    private static AssemblyGeometrySet Geometry(AssemblyDesign design,
        params AssemblyGeometryDefinition[] definitions) =>
        new(design.Id, design.Revision, 1, definitions);

    [Fact]
    public void AcceptsRevisionPinnedBoxCylinderAndSpherePrimitives()
    {
        var design = Design();
        var result = AssemblyGeometryValidator.Validate(design, Geometry(design,
            new AssemblyBoxGeometry("hull.box", "hull", "hull.local",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 40, 8, 6),
            new AssemblyCylinderGeometry("engine.cylinder", "engine", "engine.local",
                0, 0, 1, 0, 0, 0, 1, AssemblyLengthUnit.Millimetre,
                AssemblyEvidence.UserSpecified, 750, 2200),
            new AssemblySphereGeometry("sensor.sphere", "hull", "hull.local",
                2, 0, 3, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 0.25)));

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void RejectsGeometryPinnedToStaleAssemblyRevision()
    {
        var design = Design();
        var stale = Geometry(design) with { AssemblyRevision = design.Revision - 1 };

        var result = AssemblyGeometryValidator.Validate(design, stale);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.geometry.revision.mismatch");
    }

    [Fact]
    public void RejectsUnresolvedModuleAndMismatchedLocalFrame()
    {
        var design = Design();
        var result = AssemblyGeometryValidator.Validate(design, Geometry(design,
            new AssemblyBoxGeometry("missing", "not-a-module", "unknown.frame",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 1, 1, 1),
            new AssemblySphereGeometry("wrong-frame", "engine", "hull.local",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 1)));

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.module.unresolved");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.frame.mismatch");
    }

    [Fact]
    public void RejectsInvalidDimensionsTransformsAndImportedProvenance()
    {
        var design = Design();
        var result = AssemblyGeometryValidator.Validate(design, Geometry(design,
            new AssemblyBoxGeometry("bad-box", "hull", "hull.local",
                double.NaN, 0, 0, 0, 0, 0, 2, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 0, 1, 1),
            new AssemblyCylinderGeometry("bad-cylinder", "engine", "engine.local",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.Imported, -1, double.PositiveInfinity)));

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.transform.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.orientation.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.box.dimensions.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.cylinder.dimensions.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.provenance.invalid");
    }

    [Fact]
    public void RejectsDuplicateGeometryIdentifiers()
    {
        var design = Design();
        var box = new AssemblyBoxGeometry("duplicate", "hull", "hull.local",
            0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
            AssemblyEvidence.UserSpecified, 1, 1, 1);

        var result = AssemblyGeometryValidator.Validate(design, Geometry(design, box, box));

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.geometry.id.invalid");
    }
}
