using SingularityShipBuilder.Core.Assembly;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Commissioning;

/// <summary>
/// Immutable engineering provenance captured when a vessel enters commissioning.
/// These pins identify the exact inputs; they do not certify the vessel as flight-ready.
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
    AwaitingCaptainReleaseOrder,
    AwaitingClampReleaseAcknowledgements,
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
/// A domain-owned, append-only commissioning fact. Sequence and source pins are
/// explicit so a later format adapter can serialize this contract without guessing.
/// </summary>
public sealed record CommissioningEvent(
    int Sequence,
    CommissioningEventKind Kind,
    DateTimeOffset OccurredAt,
    string ActorId,
    string? EvidenceReference,
    CommissioningSourcePins SourcePins);

/// <summary>
/// Player-authorized commissioning handoff. Station permission, transfer acceptance,
/// release acknowledgements and helm departure are deliberately separate transitions.
/// </summary>
public sealed class VesselCommissioningSession
{
    private readonly List<CommissioningEvent> _events = [];
    private bool _stationAcceptedTransfer;
    private bool _vesselAcceptedTransfer;
    private bool _stationAcknowledgedRelease;
    private bool _vesselAcknowledgedRelease;

    private VesselCommissioningSession(Guid id, CommissioningSourcePins sourcePins)
    {
        Id = id;
        SourcePins = sourcePins;
    }

    public Guid Id { get; }
    public CommissioningSourcePins SourcePins { get; }
    public CommissioningState State { get; private set; } = CommissioningState.AwaitingCaptainDecision;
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
        session.Append(CommissioningEventKind.SessionStarted, occurredAt, actorId, null);
        return session;
    }

    public void RecordCaptainDecision(bool proceed, string captainId, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingCaptainDecision);
        RequireActor(captainId);
        Append(proceed ? CommissioningEventKind.CaptainApprovedCommissioning :
            CommissioningEventKind.CaptainDeclinedCommissioning, occurredAt, captainId, null);
        State = proceed ? CommissioningState.AwaitingStationPermission : CommissioningState.Aborted;
    }

    public void RecordStationPermission(
        bool approved, string stationControlId, string evidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingStationPermission);
        RequireActor(stationControlId);
        RequireEvidence(evidenceReference);
        Append(approved ? CommissioningEventKind.StationPermissionGranted :
            CommissioningEventKind.StationPermissionDenied, occurredAt, stationControlId, evidenceReference);
        State = approved ? CommissioningState.AwaitingCaptainTransferOrder :
            CommissioningState.PermissionDenied;
    }

    public void OrderClampAuthorityTransfer(
        string captainId, string orderEvidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingCaptainTransferOrder);
        RequireActor(captainId);
        RequireEvidence(orderEvidenceReference);
        Append(CommissioningEventKind.CaptainOrderedClampAuthorityTransfer,
            occurredAt, captainId, orderEvidenceReference);
        State = CommissioningState.AwaitingTransferAcknowledgements;
    }

    public void AcknowledgeClampAuthorityTransfer(
        ClampAuthorityParty party, bool accepted, string actorId,
        string evidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingTransferAcknowledgements);
        RequireParty(party);
        RequireActor(actorId);
        RequireEvidence(evidenceReference);
        if (!accepted)
        {
            Append(CommissioningEventKind.ClampAuthorityTransferRejected,
                occurredAt, actorId, evidenceReference);
            State = CommissioningState.TransferRejected;
            return;
        }

        if (party == ClampAuthorityParty.Station)
        {
            if (_stationAcceptedTransfer)
                throw new InvalidOperationException("Station transfer acceptance was already recorded.");
            _stationAcceptedTransfer = true;
            Append(CommissioningEventKind.StationAcceptedClampAuthorityTransfer,
                occurredAt, actorId, evidenceReference);
        }
        else
        {
            if (_vesselAcceptedTransfer)
                throw new InvalidOperationException("Vessel transfer acceptance was already recorded.");
            _vesselAcceptedTransfer = true;
            Append(CommissioningEventKind.VesselAcceptedClampAuthorityTransfer,
                occurredAt, actorId, evidenceReference);
        }

        if (_stationAcceptedTransfer && _vesselAcceptedTransfer)
            State = CommissioningState.AwaitingCaptainReleaseOrder;
    }

    public void OrderClampRelease(string captainId, string orderEvidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingCaptainReleaseOrder);
        RequireActor(captainId);
        RequireEvidence(orderEvidenceReference);
        Append(CommissioningEventKind.CaptainOrderedClampRelease,
            occurredAt, captainId, orderEvidenceReference);
        State = CommissioningState.AwaitingClampReleaseAcknowledgements;
    }

    public void AcknowledgeClampRelease(
        ClampAuthorityParty party, string actorId, string evidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.AwaitingClampReleaseAcknowledgements);
        RequireParty(party);
        RequireActor(actorId);
        RequireEvidence(evidenceReference);

        if (party == ClampAuthorityParty.Station)
        {
            if (_stationAcknowledgedRelease)
                throw new InvalidOperationException("Station clamp release was already acknowledged.");
            _stationAcknowledgedRelease = true;
            Append(CommissioningEventKind.StationAcknowledgedClampRelease,
                occurredAt, actorId, evidenceReference);
        }
        else
        {
            if (_vesselAcknowledgedRelease)
                throw new InvalidOperationException("Vessel clamp release was already acknowledged.");
            _vesselAcknowledgedRelease = true;
            Append(CommissioningEventKind.VesselAcknowledgedClampRelease,
                occurredAt, actorId, evidenceReference);
        }

        if (_stationAcknowledgedRelease && _vesselAcknowledgedRelease)
            State = CommissioningState.ReadyForDeparture;
    }

    public void RecordHelmDeparture(string helmId, string executionEvidenceReference, DateTimeOffset occurredAt)
    {
        RequireState(CommissioningState.ReadyForDeparture);
        RequireActor(helmId);
        RequireEvidence(executionEvidenceReference);
        Append(CommissioningEventKind.HelmExecutedDeparture,
            occurredAt, helmId, executionEvidenceReference);
        State = CommissioningState.Departed;
    }

    private void Append(
        CommissioningEventKind kind, DateTimeOffset occurredAt, string actorId, string? evidenceReference) =>
        _events.Add(new CommissioningEvent(_events.Count + 1, kind, occurredAt,
            actorId, evidenceReference, SourcePins));

    private void RequireState(CommissioningState expected)
    {
        if (State != expected)
            throw new InvalidOperationException($"Expected commissioning state {expected}, but was {State}.");
    }

    private static void RequireActor(string actorId) =>
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);

    private static void RequireEvidence(string evidenceReference) =>
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceReference);

    private static void RequireParty(ClampAuthorityParty party)
    {
        if (!Enum.IsDefined(party))
            throw new ArgumentOutOfRangeException(nameof(party));
    }
}
