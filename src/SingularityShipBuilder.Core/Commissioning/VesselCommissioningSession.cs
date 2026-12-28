using SingularityShipBuilder.Core.Assembly;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Commissioning;

/// <summary>
/// Immutable engineering provenance captured when a vessel enters commissioning.
/// These pins identify exact inputs; they do not certify the vessel as flight-ready.
/// </summary>
public sealed record CommissioningSourcePins(
    Guid ShipDesignId,
    int ShipDesignRevision,
    int PropulsionRevision,
    Guid AssemblyDesignId,
    int AssemblyDesignRevision);

public enum CommissioningState
{
    AwaitingCaptainDecision,
    AwaitingStationPermission,
    AwaitingCaptainTransferOrder,
    AwaitingTransferAcknowledgements,
    AwaitingStationTransferAcknowledgement,
    AwaitingVesselTransferAcknowledgement,
    AwaitingCaptainReleaseOrder,
    AwaitingClampReleaseAcknowledgements,
    AwaitingStationReleaseAcknowledgement,
    AwaitingVesselReleaseAcknowledgement,
    ReadyForDeparture,
    Departed,
    Aborted,
    PermissionDenied,
    TransferRejected
}

public enum ClampAuthorityParty
{
    Station,
    Vessel
}

public enum CommissioningEventKind
{
    SessionStarted,
    CaptainApprovedCommissioning,
    CaptainDeclinedCommissioning,
    StationPermissionGranted,
    StationPermissionDenied,
    CaptainOrderedClampAuthorityTransfer,
    StationAcceptedClampAuthorityTransfer,
    VesselAcceptedClampAuthorityTransfer,
    ClampAuthorityTransferRejected,
    CaptainOrderedClampRelease,
    StationAcknowledgedClampRelease,
    VesselAcknowledgedClampRelease,
    HelmExecutedDeparture
}

/// <summary>
/// A domain-owned, append-only commissioning fact. Sequence and source pins are explicit
/// so the event contract can be serialized without guessing.
/// </summary>
public sealed record CommissioningEvent(
    int Sequence,
    CommissioningEventKind Kind,
    DateTimeOffset OccurredAt,
    string ActorId,
    string? EvidenceReference,
    CommissioningSourcePins SourcePins);

/// <summary>
/// Append-only commissioning facts. Runtime transition authority belongs to FSM_API and
/// is hosted by VesselCommissioningController; this object is deliberately not a state machine.
/// </summary>
public sealed class VesselCommissioningSession
{
    private readonly List<CommissioningEvent> _events = [];

    private VesselCommissioningSession(Guid id, CommissioningSourcePins sourcePins)
    {
        Id = id;
        SourcePins = sourcePins;
    }

    public Guid Id { get; }
    public CommissioningSourcePins SourcePins { get; }
    public IReadOnlyList<CommissioningEvent> Events => _events.AsReadOnly();

    public static VesselCommissioningSession Start(
        ShipDesign ship,
        PropulsionModel propulsion,
        AssemblyDesign assembly,
        DateTimeOffset occurredAt,
        string actorId = "shipbuilder")
    {
        ArgumentNullException.ThrowIfNull(ship);
        ArgumentNullException.ThrowIfNull(propulsion);
        ArgumentNullException.ThrowIfNull(assembly);
        RequireActor(actorId);

        if (ship.Id == Guid.Empty || ship.Revision <= 0)
            throw new ArgumentException("A commissioning source requires a valid ship identity and revision.", nameof(ship));
        if (propulsion.VesselDesignId != ship.Id ||
            propulsion.VesselDesignRevision != ship.Revision || propulsion.Revision <= 0)
            throw new InvalidOperationException("Propulsion must be pinned to the exact selected ship revision.");
        if (assembly.Id == Guid.Empty || assembly.Revision <= 0 ||
            !AssemblyDesignValidator.Validate(assembly).IsValid)
            throw new InvalidOperationException("A valid, revisioned assembly design is required.");

        var pins = new CommissioningSourcePins(
            ship.Id, ship.Revision, propulsion.Revision, assembly.Id, assembly.Revision);
        var session = new VesselCommissioningSession(Guid.NewGuid(), pins);
        session.AppendFromFsm(CommissioningEventKind.SessionStarted, occurredAt, actorId, null);
        return session;
    }

    internal void AppendFromFsm(
        CommissioningEventKind kind,
        DateTimeOffset occurredAt,
        string actorId,
        string? evidenceReference)
    {
        RequireActor(actorId);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        _events.Add(new CommissioningEvent(
            _events.Count + 1, kind, occurredAt, actorId, evidenceReference, SourcePins));
    }

    private static void RequireActor(string actorId) =>
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
}
