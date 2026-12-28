using SingularityShipBuilder.Core.Arrangement;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Host-issued evidence that a crew member has reached and is authorized to use a station.
/// The host must derive this from its movement, reach and access authorities; ShipBuilder
/// validates the identity/revision binding but does not claim to prove physical proximity.
/// </summary>
public sealed record CrewStationAccessReceipt(
    string EvidenceId,
    string CrewMemberId,
    string StationId,
    int ArrangementRevision,
    bool IsGranted);

/// <summary>A current occupant assignment. It contains no player transform or movement state.</summary>
public sealed record CrewStationOccupant(string StationId, string CrewMemberId, string AccessEvidenceId);

/// <summary>
/// Immutable runtime occupancy snapshot pinned to one exact vessel interior arrangement.
/// Re-authoring the arrangement requires an explicit new occupancy session; assignments are
/// never silently carried across arrangement revisions.
/// </summary>
public sealed record CrewStationOccupancyState(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int Revision,
    IReadOnlyList<CrewStationOccupant> Occupants);

public sealed record CrewStationOccupancyIssue(string Code, string Message);

public sealed record CrewStationOccupancyResult(
    CrewStationOccupancyState? State,
    IReadOnlyList<CrewStationOccupancyIssue> Issues)
{
    public bool IsSuccess => State is not null && Issues.Count == 0;
}

/// <summary>
/// Deterministic, immutable station occupancy transitions. Movement/collision and vessel
/// simulation remain host/domain responsibilities; this service only records validated
/// crew-to-station ownership transitions.
/// </summary>
public static class CrewStationOccupancy
{
    public static CrewStationOccupancyResult Create(InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var validation = InteriorArrangementValidator.Validate(arrangement);
        if (!validation.IsValid)
            return Failure(validation.Issues.Select(issue =>
                new CrewStationOccupancyIssue("occupancy.arrangement.invalid",
                    $"Arrangement issue {issue.Code}: {issue.Message}")));

        return Success(new CrewStationOccupancyState(
            arrangement.VesselDesignId,
            arrangement.VesselDesignRevision,
            arrangement.Revision,
            1,
            Array.Empty<CrewStationOccupant>()));
    }

    public static CrewStationOccupancyResult Occupy(
        CrewStationOccupancyState current,
        InteriorArrangement arrangement,
        int expectedOccupancyRevision,
        CrewStationAccessReceipt access)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(arrangement);
        ArgumentNullException.ThrowIfNull(access);

        var issues = ValidateSnapshot(current, arrangement, expectedOccupancyRevision);
        if (current.Occupants is null)
            return Failure(issues);
        if (string.IsNullOrWhiteSpace(access.EvidenceId) ||
            string.IsNullOrWhiteSpace(access.CrewMemberId) ||
            string.IsNullOrWhiteSpace(access.StationId))
            issues.Add(new("occupancy.access.identity.invalid",
                "Access evidence, crew-member identity and station identity are required."));
        if (access.ArrangementRevision != arrangement.Revision)
            issues.Add(new("occupancy.access.arrangement.stale",
                "Access evidence must target the current interior-arrangement revision."));
        if (!access.IsGranted)
            issues.Add(new("occupancy.access.denied",
                "The host did not grant access to this crew station."));
        if (!arrangement.Stations.Any(station => station.Id == access.StationId))
            issues.Add(new("occupancy.station.missing",
                $"Crew station '{access.StationId}' is not installed in this arrangement."));
        if (current.Occupants.Any(item => item.StationId == access.StationId))
            issues.Add(new("occupancy.station.occupied",
                $"Crew station '{access.StationId}' is already occupied."));
        if (current.Occupants.Any(item => item.CrewMemberId == access.CrewMemberId))
            issues.Add(new("occupancy.crew_member.already_occupying",
                $"Crew member '{access.CrewMemberId}' already occupies a station."));

        if (issues.Count > 0)
            return Failure(issues);

        var next = current with
        {
            Revision = checked(current.Revision + 1),
            Occupants = Array.AsReadOnly(current.Occupants.Append(
                new CrewStationOccupant(access.StationId, access.CrewMemberId, access.EvidenceId)).ToArray())
        };
        return Success(next);
    }

    public static CrewStationOccupancyResult Release(
        CrewStationOccupancyState current,
        InteriorArrangement arrangement,
        int expectedOccupancyRevision,
        string crewMemberId,
        string stationId)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = ValidateSnapshot(current, arrangement, expectedOccupancyRevision);
        if (current.Occupants is null)
            return Failure(issues);
        if (string.IsNullOrWhiteSpace(crewMemberId) || string.IsNullOrWhiteSpace(stationId))
            issues.Add(new("occupancy.release.identity.invalid",
                "Crew-member identity and station identity are required."));

        var occupant = current.Occupants.FirstOrDefault(item => item.StationId == stationId);
        if (occupant is null)
            issues.Add(new("occupancy.station.not_occupied",
                $"Crew station '{stationId}' is not occupied."));
        else if (occupant.CrewMemberId != crewMemberId)
            issues.Add(new("occupancy.release.not_owner",
                $"Crew member '{crewMemberId}' cannot release station '{stationId}' occupied by another crew member."));

        if (issues.Count > 0)
            return Failure(issues);

        var next = current with
        {
            Revision = checked(current.Revision + 1),
            Occupants = Array.AsReadOnly(current.Occupants
                .Where(item => item.StationId != stationId).ToArray())
        };
        return Success(next);
    }

    private static List<CrewStationOccupancyIssue> ValidateSnapshot(
        CrewStationOccupancyState current,
        InteriorArrangement arrangement,
        int expectedRevision)
    {
        var issues = new List<CrewStationOccupancyIssue>();
        var arrangementValidation = InteriorArrangementValidator.Validate(arrangement);
        if (!arrangementValidation.IsValid)
            issues.Add(new("occupancy.arrangement.invalid",
                "The supplied interior arrangement does not pass current validation."));
        if (current.VesselDesignId != arrangement.VesselDesignId ||
            current.VesselDesignRevision != arrangement.VesselDesignRevision ||
            current.ArrangementRevision != arrangement.Revision)
            issues.Add(new("occupancy.arrangement.stale",
                "Occupancy state must target the exact current vessel and interior-arrangement revisions."));
        if (current.Revision != expectedRevision)
            issues.Add(new("occupancy.revision.conflict",
                $"Expected occupancy revision {expectedRevision}, but current revision is {current.Revision}."));
        if (current.Revision <= 0 || current.Occupants is null)
            issues.Add(new("occupancy.state.invalid",
                "Occupancy state must have a positive revision and an occupant collection."));
        else
        {
            if (current.Occupants.GroupBy(item => item.StationId, StringComparer.Ordinal).Any(group => group.Count() > 1))
                issues.Add(new("occupancy.state.duplicate_station", "A station cannot have multiple occupants."));
            if (current.Occupants.GroupBy(item => item.CrewMemberId, StringComparer.Ordinal).Any(group => group.Count() > 1))
                issues.Add(new("occupancy.state.duplicate_crew_member", "A crew member cannot occupy multiple stations."));
            foreach (var item in current.Occupants)
            {
                if (!arrangement.Stations.Any(station => station.Id == item.StationId) ||
                    string.IsNullOrWhiteSpace(item.CrewMemberId) ||
                    string.IsNullOrWhiteSpace(item.AccessEvidenceId))
                    issues.Add(new("occupancy.state.assignment.invalid",
                        $"Occupancy assignment for station '{item.StationId}' is invalid for this arrangement."));
            }
        }
        return issues;
    }

    private static CrewStationOccupancyResult Success(CrewStationOccupancyState state) =>
        new(state, Array.Empty<CrewStationOccupancyIssue>());

    private static CrewStationOccupancyResult Failure(IEnumerable<CrewStationOccupancyIssue> issues) =>
        new(null, Array.AsReadOnly(issues.ToArray()));
}
