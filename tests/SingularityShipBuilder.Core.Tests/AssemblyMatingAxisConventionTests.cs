using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyMatingAxisConventionTests
{
    private static AssemblyDesign Design() =>
        AssemblyDesign.Create("Axis mating fixture", AssemblyDesignKind.Vessel, "hull",
            [
                new("hull", "Hull", "hull", null, "hull.frame", AssemblyModuleStatus.Defined),
                new("engine", "Engine", "engine", "hull", "engine.frame", AssemblyModuleStatus.Defined)
            ],
            [
                new("hull.mount", "hull", "mount", "hardpoint", "hull.frame"),
                new("engine.mount", "engine", "mount", "hardpoint", "engine.frame")
            ],
            [
                new("engine.mount.attachment", "hull.mount", "engine.mount",
                    AssemblyAttachmentKind.Rigid, AssemblyEvidence.UserSpecified)
            ],
            placements:
            [
                new("engine", "hull.frame", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);

    private static AssemblyInterfaceAnchorSet Anchors(AssemblyDesign design, bool childOpposed)
    {
        // 180 degrees about X maps the child-local +Z axis to assembly-root -Z.
        var childQx = childOpposed ? 1d : 0d;
        var childQw = childOpposed ? 0d : 1d;
        return new(design.Id, design.Revision, 7,
            [
                new("hull.mount", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified),
                new("engine.mount", 0, 0, 0, childQx, 0, 0, childQw,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);
    }

    private static AssemblyMatingAxisConventionSet Convention(
        AssemblyDesign design, AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisRelationship relationship = AssemblyMatingAxisRelationship.Opposed) =>
        new(design.Id, design.Revision, anchors.AnchorRevision, 1,
            [
                new("engine.mount.attachment", "hull.mount", "engine.mount",
                    0, 0, 1, 0, 0, 1, relationship,
                    AssemblyEvidence.UserSpecified)
            ]);

    [Fact]
    public void AcceptsOpposedAxesAfterResolvingAuthoredInterfaceOrientations()
    {
        var design = Design();
        var anchors = Anchors(design, childOpposed: true);
        var conventions = Convention(design, anchors);
        var poses = AssemblyInterfaceAnchorResolver.Resolve(design, anchors);

        var result = AssemblyMatingAxisAssessor.Assess(design, anchors, conventions,
            poses, "engine.mount.attachment", 0.001);

        Assert.True(result.IsEvaluable);
        Assert.Equal(Math.PI, result.MeasuredAxisAngleRadians, 8);
        Assert.Equal(Math.PI, result.TargetAxisAngleRadians, 8);
        Assert.Equal(0, result.AngularDeviationRadians, 8);
        Assert.True(result.IsWithinCriteria);
    }

    [Fact]
    public void RejectsParallelAxesWhenConventionRequiresOpposedAxes()
    {
        var design = Design();
        var anchors = Anchors(design, childOpposed: false);
        var result = AssemblyMatingAxisAssessor.Assess(design, anchors,
            Convention(design, anchors),
            AssemblyInterfaceAnchorResolver.Resolve(design, anchors),
            "engine.mount.attachment", 0.01);

        Assert.True(result.IsEvaluable);
        Assert.Equal(0, result.MeasuredAxisAngleRadians, 8);
        Assert.Equal(Math.PI, result.TargetAxisAngleRadians, 8);
        Assert.False(result.IsWithinCriteria);
    }

    [Fact]
    public void SupportsExplicitAlignedAxisConvention()
    {
        var design = Design();
        var anchors = Anchors(design, childOpposed: false);
        var result = AssemblyMatingAxisAssessor.Assess(design, anchors,
            Convention(design, anchors, AssemblyMatingAxisRelationship.Aligned),
            AssemblyInterfaceAnchorResolver.Resolve(design, anchors),
            "engine.mount.attachment", 0.001);

        Assert.True(result.IsWithinCriteria);
        Assert.Equal(0, result.AngularDeviationRadians, 8);
    }

    [Fact]
    public void RejectsStalePinsAndNonUnitAuthoredAxes()
    {
        var design = Design();
        var anchors = Anchors(design, childOpposed: true);
        var conventions = Convention(design, anchors) with
        {
            AssemblyRevision = design.Revision - 1,
            Conventions =
            [
                Convention(design, anchors).Conventions[0] with { ParentAxisZ = 2 }
            ]
        };

        var result = AssemblyMatingAxisAssessor.Assess(design, anchors, conventions,
            AssemblyInterfaceAnchorResolver.Resolve(design, anchors),
            "engine.mount.attachment", 0.01);

        Assert.False(result.IsEvaluable);
        Assert.Contains("assembly.mating-axis.revision.mismatch", result.IssueCodes);
        Assert.Contains("assembly.mating-axis.axis.invalid", result.IssueCodes);
    }

    [Fact]
    public void RejectsConventionThatDoesNotMatchDeclaredAttachmentPair()
    {
        var design = Design();
        var anchors = Anchors(design, childOpposed: true);
        var conventions = Convention(design, anchors) with
        {
            Conventions =
            [
                Convention(design, anchors).Conventions[0] with
                { ChildInterfaceId = "hull.mount" }
            ]
        };

        var result = AssemblyMatingAxisAssessor.Assess(design, anchors, conventions,
            AssemblyInterfaceAnchorResolver.Resolve(design, anchors),
            "engine.mount.attachment", 0.01);

        Assert.False(result.IsEvaluable);
        Assert.Contains("assembly.mating-axis.attachment.unresolved", result.IssueCodes);
    }
}
