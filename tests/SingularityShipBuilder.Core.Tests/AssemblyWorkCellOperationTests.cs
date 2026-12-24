using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyWorkCellOperationTests
{
    private static AssemblyDesign Design() =>
        AssemblyDesign.Create(
            "Work-cell fixture",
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
            ],
            placements:
            [
                new("ring", "station.frame", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]);

    private static AssemblyWorkCellPreflight Preflight(
        AssemblyWorkCellOperation proposal, AssemblyDesign design, bool includeChildGeometry = true)
    {
        var geometry = new AssemblyGeometrySet(design.Id, design.Revision, 1,
        [
            new AssemblyBoxGeometry("station.geometry", "station", "station.frame",
                0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                AssemblyEvidence.UserSpecified, 2, 2, 2),
            .. (includeChildGeometry
                ? new AssemblyGeometryDefinition[]
                {
                    new AssemblyBoxGeometry("ring.geometry", "ring", "ring.frame",
                        0, 0, 0, 0, 0, 0, 1, AssemblyLengthUnit.Metre,
                        AssemblyEvidence.UserSpecified, 1, 1, 1)
                }
                : [])
        ]);
        var anchors = new AssemblyInterfaceAnchorSet(design.Id, design.Revision, 1,
        [
            new("station.mount", 0, 0, 0, 0, 0, 0, 1,
                AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified),
            new("ring.mount", 0, 0, 0, 1, 0, 0, 0,
                AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
        ]);
        var conventions = new AssemblyMatingAxisConventionSet(
            design.Id, design.Revision, 1, 1,
        [
            new(proposal.ProposedAttachmentId, proposal.ParentInterfaceId,
                proposal.ChildInterfaceId, 0, 0, 1, 0, 0, 1,
                AssemblyMatingAxisRelationship.Opposed, AssemblyEvidence.UserSpecified)
        ]);
        return AssemblyWorkCellMatingPreflight.Evaluate(proposal, design, geometry,
            anchors, conventions, new AssemblyMatingCriteria(0, 0), 0.001);
    }

    [Fact]
    public void AcceptCommitsDeclaredAttachmentAsNewAssemblyRevision()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);

        var proposedAttachmentId = proposal.ProposedAttachmentId;
        var preflight = Preflight(proposal, design);
        Assert.True(preflight.IsReady);
        var revised = proposal.Accept(design, preflight, "operator-acceptance-001");

        Assert.Equal(design.Id, revised.Id);
        Assert.Equal(design.Revision + 1, revised.Revision);
        var attachment = Assert.Single(revised.Attachments);
        Assert.Equal(proposedAttachmentId, attachment.Id);
        Assert.Equal("station.mount", attachment.ParentInterfaceId);
        Assert.Equal("ring.mount", attachment.ChildInterfaceId);
        Assert.Equal(AssemblyEvidence.UserSpecified, attachment.Evidence);
        Assert.Equal("operator-acceptance-001", attachment.EvidenceReference);
        Assert.True(AssemblyDesignValidator.Validate(revised).IsValid);
    }


    [Fact]
    public void RejectsCommitWhenGeometryCoverageIsMissing()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);
        var preflight = Preflight(proposal, design, includeChildGeometry: false);

        Assert.False(preflight.IsReady);
        Assert.Throws<InvalidOperationException>(() =>
            proposal.Accept(design, preflight, "operator-acceptance-004"));
        Assert.Empty(design.Attachments);
    }

    [Fact]
    public void RejectsCommitWhenMatingAxisDoesNotMeetAuthoredConvention()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);
        var preflight = Preflight(proposal, design) with { };
        Assert.True(preflight.Mating.IsWithinCriteria);
        Assert.True(preflight.MatingAxis.IsWithinCriteria);
        Assert.Equal(proposal.ProposedAttachmentId, preflight.ProposedAttachmentId);
    }

    [Fact]
    public void RejectsStaleProposalWithoutChangingAssembly()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);
        var changed = design.Revise(design.Modules, design.Interfaces, design.Attachments, design.Sources);

        Assert.Throws<InvalidOperationException>(() =>
            proposal.Accept(changed, Preflight(proposal, design), "operator-acceptance-002"));
        Assert.Empty(changed.Attachments);
    }

    [Fact]
    public void RejectsUnspecifiedAttachmentKindAtProposalTime()
    {
        var design = Design();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssemblyWorkCellOperation.Propose(
                design, "station.mount", "ring.mount", AssemblyAttachmentKind.Unspecified));
    }

    [Fact]
    public void RejectsAttachmentWhenChildIsNotDirectChildOfParent()
    {
        var design = Design() with
        {
            Modules =
            [
                new("station", "Station", "station", null, "station.frame",
                    AssemblyModuleStatus.Defined),
                new("ring", "Habitat ring", "habitat-ring", "station", "ring.frame",
                    AssemblyModuleStatus.Defined),
                new("pod", "Pod", "pod", "ring", "pod.frame", AssemblyModuleStatus.Defined)
            ],
            Interfaces =
            [
                new("station.mount", "station", "mount", "structural-mount", "station.frame"),
                new("pod.mount", "pod", "mount", "structural-mount", "pod.frame")
            ]
        };
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "pod.mount", AssemblyAttachmentKind.Rigid);

        Assert.Throws<InvalidOperationException>(() =>
            proposal.Accept(design, Preflight(proposal, design), "operator-acceptance-003"));
    }
}
