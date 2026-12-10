using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralMemberEndReleaseTests
{
    private static readonly Guid DesignId = Guid.Parse("e69f79f0-48f8-45c8-bb95-2e18f4c70c2a");

    private static StructuralModel CreateModel() =>
        StructuralModel.Create(DesignId, 3,
            nodes:
            [
                new("a", "A", new("vessel", 0m, 0m, 0m)),
                new("b", "B", new("vessel", 1m, 0m, 0m))
            ],
            members:
            [
                new("keel", "Keel", StructuralMemberKind.Keel, "a", "b", "box", "steel")
            ]);

    [Fact]
    public void ValidMemberEndReleasesAreAccepted()
    {
        var model = CreateModel();
        var set = StructuralMemberEndReleaseSet.Create(model,
        [
            new("keel", StructuralMemberEnd.Start,
                [StructuralDegreeOfFreedom.RotationY, StructuralDegreeOfFreedom.RotationZ])
        ]);

        var result = StructuralMemberEndReleaseValidator.Validate(model, set);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingMembersAndDuplicateEndDeclarationsAreRejected()
    {
        var model = CreateModel();
        var release = new StructuralMemberEndRelease("missing", StructuralMemberEnd.Start, []);
        var set = StructuralMemberEndReleaseSet.Create(model,
        [
            release,
            release with { MemberId = "keel" },
            release with { MemberId = "keel" }
        ]);

        var result = StructuralMemberEndReleaseValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.member-release.member.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.member-release.end.duplicate");
    }

    [Fact]
    public void DuplicateDegreesOfFreedomAndUnsourcedImportedReleasesAreRejected()
    {
        var model = CreateModel();
        var set = StructuralMemberEndReleaseSet.Create(model,
        [
            new("keel", StructuralMemberEnd.End,
                [StructuralDegreeOfFreedom.RotationX, StructuralDegreeOfFreedom.RotationX],
                StructuralLoadEvidence.Imported)
        ]);

        var result = StructuralMemberEndReleaseValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.member-release.dof.duplicate");
        Assert.Contains(result.Issues, x => x.Code == "structure.member-release.provenance.missing");
    }

    [Fact]
    public void ReleaseSetIsPinnedToExactModelRevision()
    {
        var model = CreateModel();
        var set = StructuralMemberEndReleaseSet.Create(model) with { StructuralModelRevision = 2 };

        var result = StructuralMemberEndReleaseValidator.Validate(model, set);

        Assert.Contains(result.Issues,
            x => x.Code == "structure.member-release.structure.revision.mismatch");
    }

    [Fact]
    public void RevisionAdvancesWithoutChangingModelIdentity()
    {
        var model = CreateModel();
        var original = StructuralMemberEndReleaseSet.Create(model);
        var revised = original.Revise([]);

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(model.VesselDesignId, revised.VesselDesignId);
        Assert.Equal(model.Revision, revised.StructuralModelRevision);
    }
}
