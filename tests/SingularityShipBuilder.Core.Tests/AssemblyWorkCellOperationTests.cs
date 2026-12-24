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
            ]);

    [Fact]
    public void AcceptCommitsDeclaredAttachmentAsNewAssemblyRevision()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);

        var proposedAttachmentId = proposal.ProposedAttachmentId;
        var revised = proposal.Accept(design, "operator-acceptance-001");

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
    public void RejectsStaleProposalWithoutChangingAssembly()
    {
        var design = Design();
        var proposal = AssemblyWorkCellOperation.Propose(
            design, "station.mount", "ring.mount", AssemblyAttachmentKind.Rigid);
        var changed = design.Revise(design.Modules, design.Interfaces, design.Attachments, design.Sources);

        Assert.Throws<InvalidOperationException>(() =>
            proposal.Accept(changed, "operator-acceptance-002"));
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
            proposal.Accept(design, "operator-acceptance-003"));
    }
}
