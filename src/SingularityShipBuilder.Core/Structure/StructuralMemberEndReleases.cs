namespace SingularityShipBuilder.Core.Structure;

/// <summary>The end of a member at which an idealized kinematic release is declared.</summary>
public enum StructuralMemberEnd
{
    Start,
    End
}

/// <summary>
/// Declares degrees of freedom released at one member end. This is an idealized
/// kinematic authoring input, not a spring, joint, connector stiffness or solver element.
/// </summary>
public sealed record StructuralMemberEndRelease(
    string MemberId,
    StructuralMemberEnd End,
    IReadOnlyList<StructuralDegreeOfFreedom> ReleasedDegreesOfFreedom,
    StructuralLoadEvidence Evidence = StructuralLoadEvidence.UserSpecified,
    string? EvidenceReference = null);

/// <summary>
/// Revision-pinned member-end release declarations for one exact vessel and structural model.
/// This set is deliberately separate from nodal supports: releases describe member connectivity,
/// while supports describe restraints against a reference frame.
/// </summary>
public sealed record StructuralMemberEndReleaseSet(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int StructuralModelRevision,
    int Revision,
    IReadOnlyList<StructuralMemberEndRelease> Releases)
{
    public static StructuralMemberEndReleaseSet Create(
        StructuralModel model,
        IEnumerable<StructuralMemberEndRelease>? releases = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision, 1,
            (releases ?? []).ToArray());
    }

    public StructuralMemberEndReleaseSet Revise(IEnumerable<StructuralMemberEndRelease> releases) =>
        this with { Revision = checked(Revision + 1), Releases = releases.ToArray() };
}

public sealed record StructuralMemberEndReleaseIssue(string Code, string Message);
public sealed record StructuralMemberEndReleaseValidation(
    IReadOnlyList<StructuralMemberEndReleaseIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates release identity, member references and duplicate DOFs only. It does not
/// infer physical joint behavior, stiffness, force transfer, stability or solver semantics.
/// </summary>
public static class StructuralMemberEndReleaseValidator
{
    public static StructuralMemberEndReleaseValidation Validate(
        StructuralModel model,
        StructuralMemberEndReleaseSet releaseSet)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(releaseSet);
        var issues = new List<StructuralMemberEndReleaseIssue>();

        if (releaseSet.VesselDesignId != model.VesselDesignId)
            issues.Add(new("structure.member-release.design.identity.mismatch",
                "Member-end releases belong to a different vessel-design identity."));
        if (releaseSet.VesselDesignRevision != model.VesselDesignRevision)
            issues.Add(new("structure.member-release.design.revision.mismatch",
                "Member-end releases target a different vessel-design revision."));
        if (releaseSet.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.member-release.structure.revision.mismatch",
                "Member-end releases target a different structural-model revision."));
        if (releaseSet.Revision <= 0)
            issues.Add(new("structure.member-release.revision.invalid",
                "Member-end release-set revision must be positive."));
        if (releaseSet.Releases is null)
        {
            issues.Add(new("structure.member-release.items.missing",
                "A member-end release set must contain a release collection."));
            return new(issues);
        }

        var memberIds = model.Members
            .Where(member => member is not null && !string.IsNullOrWhiteSpace(member.Id))
            .Select(member => member.Id)
            .ToHashSet(StringComparer.Ordinal);
        var seenEnds = new HashSet<(string MemberId, StructuralMemberEnd End)>();

        foreach (var release in releaseSet.Releases)
        {
            if (release is null)
            {
                issues.Add(new("structure.member-release.null",
                    "A member-end release set cannot contain a null release."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(release.MemberId) || !memberIds.Contains(release.MemberId))
                issues.Add(new("structure.member-release.member.missing",
                    $"Member-end release references missing member '{release.MemberId}'."));

            if (!Enum.IsDefined(release.End) || !Enum.IsDefined(release.Evidence))
                issues.Add(new("structure.member-release.classification.invalid",
                    "Member-end release contains an unknown end or evidence classification."));

            if (!seenEnds.Add((release.MemberId, release.End)))
                issues.Add(new("structure.member-release.end.duplicate",
                    $"Member '{release.MemberId}' end '{release.End}' has more than one release declaration."));

            if (release.ReleasedDegreesOfFreedom is null)
            {
                issues.Add(new("structure.member-release.dofs.missing",
                    $"Member '{release.MemberId}' end '{release.End}' needs a degree-of-freedom collection."));
                continue;
            }

            var seenDofs = new HashSet<StructuralDegreeOfFreedom>();
            foreach (var degreeOfFreedom in release.ReleasedDegreesOfFreedom)
            {
                if (!Enum.IsDefined(degreeOfFreedom))
                    issues.Add(new("structure.member-release.dof.invalid",
                        $"Member '{release.MemberId}' end '{release.End}' contains an unknown degree of freedom."));
                if (!seenDofs.Add(degreeOfFreedom))
                    issues.Add(new("structure.member-release.dof.duplicate",
                        $"Member '{release.MemberId}' end '{release.End}' repeats degree of freedom '{degreeOfFreedom}'."));
            }

            if (release.Evidence == StructuralLoadEvidence.Imported &&
                string.IsNullOrWhiteSpace(release.EvidenceReference))
                issues.Add(new("structure.member-release.provenance.missing",
                    $"Imported release at member '{release.MemberId}' end '{release.End}' needs an evidence reference."));
        }

        return new(issues);
    }
}
