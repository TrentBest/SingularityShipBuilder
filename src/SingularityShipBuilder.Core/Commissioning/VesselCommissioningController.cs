using TheSingularityWorkshop.FSM_API;
using SingularityShipBuilder.Core.Assembly;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Commissioning;

/// <summary>
/// Executes commissioning commands through the canonical FSM_API runtime.
/// The session remains an append-only domain ledger; FSMHandle.CurrentState is the
/// authoritative live lifecycle state.
/// </summary>
public sealed class VesselCommissioningController : IDisposable
{
    private const string ProcessingGroup = "ShipBuilder.Commissioning";
    private const string DefinitionName = "VesselCommissioning";
    private static readonly object DefinitionLock = new();
    private static bool _definitionRegistered;

    private readonly CommissioningFsmContext _context;
    private readonly FSMHandle _handle;
    private bool _disposed;

    private VesselCommissioningController(VesselCommissioningSession session)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        EnsureDefinition();
        _context = new CommissioningFsmContext(session);
        _handle = FsmApi.Create.CreateInstance(DefinitionName, _context, ProcessingGroup);
    }

    public VesselCommissioningSession Session { get; }
    public IReadOnlyList<CommissioningEvent> Events => Session.Events;

    /// <summary>The live state reported by FSM_API, not a second domain state variable.</summary>
    public CommissioningState State => Enum.Parse<CommissioningState>(_handle.CurrentState);

    public static VesselCommissioningController Start(
        ShipDesign ship,
        PropulsionModel propulsion,
        AssemblyDesign assembly,
        DateTimeOffset occurredAt,
        string actorId = "shipbuilder") =>
        new(VesselCommissioningSession.Start(ship, propulsion, assembly, occurredAt, actorId));

    public void RecordCaptainDecision(bool proceed, string captainId, DateTimeOffset occurredAt) =>
        Submit(new PendingCommissioningCommand(
            proceed ? CommissioningEventKind.CaptainApprovedCommissioning :
                CommissioningEventKind.CaptainDeclinedCommissioning,
            captainId, null, occurredAt));

    public void RecordStationPermission(
        bool approved, string stationControlId, string evidenceReference, DateTimeOffset occurredAt) =>
        Submit(new PendingCommissioningCommand(
            approved ? CommissioningEventKind.StationPermissionGranted :
                CommissioningEventKind.StationPermissionDenied,
            stationControlId, evidenceReference, occurredAt));

    public void OrderClampAuthorityTransfer(
        string captainId, string orderEvidenceReference, DateTimeOffset occurredAt) =>
        Submit(new PendingCommissioningCommand(
            CommissioningEventKind.CaptainOrderedClampAuthorityTransfer,
            captainId, orderEvidenceReference, occurredAt));

    public void AcknowledgeClampAuthorityTransfer(
        ClampAuthorityParty party, bool accepted, string actorId,
        string evidenceReference, DateTimeOffset occurredAt)
    {
        RequireParty(party);
        Submit(new PendingCommissioningCommand(
            accepted
                ? party == ClampAuthorityParty.Station
                    ? CommissioningEventKind.StationAcceptedClampAuthorityTransfer
                    : CommissioningEventKind.VesselAcceptedClampAuthorityTransfer
                : CommissioningEventKind.ClampAuthorityTransferRejected,
            actorId, evidenceReference, occurredAt, party));
    }

    public void OrderClampRelease(string captainId, string orderEvidenceReference, DateTimeOffset occurredAt) =>
        Submit(new PendingCommissioningCommand(
            CommissioningEventKind.CaptainOrderedClampRelease,
            captainId, orderEvidenceReference, occurredAt));

    public void AcknowledgeClampRelease(
        ClampAuthorityParty party, string actorId, string evidenceReference, DateTimeOffset occurredAt)
    {
        RequireParty(party);
        Submit(new PendingCommissioningCommand(
            party == ClampAuthorityParty.Station
                ? CommissioningEventKind.StationAcknowledgedClampRelease
                : CommissioningEventKind.VesselAcknowledgedClampRelease,
            actorId, evidenceReference, occurredAt, party));
    }

    public void RecordHelmDeparture(string helmId, string executionEvidenceReference, DateTimeOffset occurredAt) =>
        Submit(new PendingCommissioningCommand(
            CommissioningEventKind.HelmExecutedDeparture,
            helmId, executionEvidenceReference, occurredAt));

    private void Submit(PendingCommissioningCommand command)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.ActorId);
        var requiresEvidence = command.Kind is not (
            CommissioningEventKind.SessionStarted or
            CommissioningEventKind.CaptainApprovedCommissioning or
            CommissioningEventKind.CaptainDeclinedCommissioning);
        if (requiresEvidence)
            ArgumentException.ThrowIfNullOrWhiteSpace(command.EvidenceReference);
        else if (command.EvidenceReference is not null)
            throw new ArgumentException("This commissioning command does not accept an evidence reference.", nameof(command));
        if (_context.PendingCommand is not null)
            throw new InvalidOperationException("A commissioning command is already being evaluated.");

        var previousState = _handle.CurrentState;
        _context.PendingCommand = command;
        try
        {
            FsmApi.Interaction.Update(ProcessingGroup);
            if (string.Equals(previousState, _handle.CurrentState, StringComparison.Ordinal) ||
                _context.PendingCommand is not null)
            {
                _context.PendingCommand = null;
                throw new InvalidOperationException(
                    $"FSM_API rejected command {command.Kind} while commissioning was in {previousState}.");
            }
        }
        catch
        {
            _context.PendingCommand = null;
            throw;
        }
    }

    private static void EnsureDefinition()
    {
        lock (DefinitionLock)
        {
            if (_definitionRegistered)
                return;

            var builder = FsmApi.Create.CreateFiniteStateMachine(
                DefinitionName, processRate: -1, processingGroup: ProcessingGroup);

            foreach (var state in Enum.GetNames<CommissioningState>())
            {
                builder.State(state, onEnter: null, onUpdate: null,
                    onExit: context => ((CommissioningFsmContext)context).CommitPending());
            }

            builder.WithInitialState(nameof(CommissioningState.AwaitingCaptainDecision));

            Add(builder, CommissioningState.AwaitingCaptainDecision,
                CommissioningState.AwaitingStationPermission,
                c => Is(c, CommissioningEventKind.CaptainApprovedCommissioning));
            Add(builder, CommissioningState.AwaitingCaptainDecision,
                CommissioningState.Aborted,
                c => Is(c, CommissioningEventKind.CaptainDeclinedCommissioning));

            Add(builder, CommissioningState.AwaitingStationPermission,
                CommissioningState.AwaitingCaptainTransferOrder,
                c => Is(c, CommissioningEventKind.StationPermissionGranted));
            Add(builder, CommissioningState.AwaitingStationPermission,
                CommissioningState.PermissionDenied,
                c => Is(c, CommissioningEventKind.StationPermissionDenied));

            Add(builder, CommissioningState.AwaitingCaptainTransferOrder,
                CommissioningState.AwaitingTransferAcknowledgements,
                c => Is(c, CommissioningEventKind.CaptainOrderedClampAuthorityTransfer));

            Add(builder, CommissioningState.AwaitingTransferAcknowledgements,
                CommissioningState.TransferRejected,
                c => Is(c, CommissioningEventKind.ClampAuthorityTransferRejected));
            Add(builder, CommissioningState.AwaitingTransferAcknowledgements,
                CommissioningState.AwaitingVesselTransferAcknowledgement,
                c => IsTransferAcceptance(c, ClampAuthorityParty.Station));
            Add(builder, CommissioningState.AwaitingTransferAcknowledgements,
                CommissioningState.AwaitingStationTransferAcknowledgement,
                c => IsTransferAcceptance(c, ClampAuthorityParty.Vessel));

            Add(builder, CommissioningState.AwaitingVesselTransferAcknowledgement,
                CommissioningState.TransferRejected,
                c => Is(c, CommissioningEventKind.ClampAuthorityTransferRejected));
            Add(builder, CommissioningState.AwaitingVesselTransferAcknowledgement,
                CommissioningState.AwaitingCaptainReleaseOrder,
                c => IsTransferAcceptance(c, ClampAuthorityParty.Vessel));

            Add(builder, CommissioningState.AwaitingStationTransferAcknowledgement,
                CommissioningState.TransferRejected,
                c => Is(c, CommissioningEventKind.ClampAuthorityTransferRejected));
            Add(builder, CommissioningState.AwaitingStationTransferAcknowledgement,
                CommissioningState.AwaitingCaptainReleaseOrder,
                c => IsTransferAcceptance(c, ClampAuthorityParty.Station));

            Add(builder, CommissioningState.AwaitingCaptainReleaseOrder,
                CommissioningState.AwaitingClampReleaseAcknowledgements,
                c => Is(c, CommissioningEventKind.CaptainOrderedClampRelease));

            Add(builder, CommissioningState.AwaitingClampReleaseAcknowledgements,
                CommissioningState.AwaitingVesselReleaseAcknowledgement,
                c => Is(c, CommissioningEventKind.StationAcknowledgedClampRelease));
            Add(builder, CommissioningState.AwaitingClampReleaseAcknowledgements,
                CommissioningState.AwaitingStationReleaseAcknowledgement,
                c => Is(c, CommissioningEventKind.VesselAcknowledgedClampRelease));

            Add(builder, CommissioningState.AwaitingVesselReleaseAcknowledgement,
                CommissioningState.ReadyForDeparture,
                c => Is(c, CommissioningEventKind.VesselAcknowledgedClampRelease));
            Add(builder, CommissioningState.AwaitingStationReleaseAcknowledgement,
                CommissioningState.ReadyForDeparture,
                c => Is(c, CommissioningEventKind.StationAcknowledgedClampRelease));

            Add(builder, CommissioningState.ReadyForDeparture,
                CommissioningState.Departed,
                c => Is(c, CommissioningEventKind.HelmExecutedDeparture));

            builder.BuildDefinition();
            _definitionRegistered = true;
        }
    }

    private static void Add(
        FSMBuilder builder,
        CommissioningState from,
        CommissioningState to,
        Func<CommissioningFsmContext, bool> condition) =>
        builder.Transition(from.ToString(), to.ToString(),
            context => condition((CommissioningFsmContext)context));

    private static bool Is(CommissioningFsmContext context, CommissioningEventKind kind) =>
        context.PendingCommand?.Kind == kind;

    private static bool IsTransferAcceptance(
        CommissioningFsmContext context, ClampAuthorityParty party) =>
        context.PendingCommand is { Kind: CommissioningEventKind.StationAcceptedClampAuthorityTransfer or
            CommissioningEventKind.VesselAcceptedClampAuthorityTransfer } command &&
        command.Party == party;

    private static void RequireParty(ClampAuthorityParty party)
    {
        if (!Enum.IsDefined(party))
            throw new ArgumentOutOfRangeException(nameof(party));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _context.IsValid = false;
        FsmApi.Interaction.DestroyInstance(_handle);
        _disposed = true;
    }

    private sealed record PendingCommissioningCommand(
        CommissioningEventKind Kind,
        string ActorId,
        string? EvidenceReference,
        DateTimeOffset OccurredAt,
        ClampAuthorityParty? Party = null);

    private sealed class CommissioningFsmContext(VesselCommissioningSession session) : IStateContext
    {
        public string Name { get; set; } = $"Commissioning:{session.Id:D}";
        public bool IsValid { get; set; } = true;
        public PendingCommissioningCommand? PendingCommand { get; set; }

        public void CommitPending()
        {
            var command = PendingCommand;
            if (command is null)
                return;
            session.AppendFromFsm(command.Kind, command.OccurredAt, command.ActorId, command.EvidenceReference);
            PendingCommand = null;
        }
    }
}
