using System.Buffers.Binary;
using System.Text;
using SingularityShipBuilder.Core.Commissioning;
using TheSingularityWorkshop.FSM_Serialization;

namespace SingularityShipBuilder.Core.Serialization;

/// <summary>
/// ShipBuilder-owned version 1 codec for the append-only vessel commissioning event log.
/// This serializes domain facts only; it is not an FSM_API runtime snapshot.
/// </summary>
public sealed class VesselCommissioningEventLog : IBinaryPackable, IBinaryUnpackable
{
    private const ushort FormatVersion = 1;
    private const int MaximumPayloadBytes = 1024 * 1024;
    private const int MaximumEvents = 4096;
    private const int MaximumActorBytes = 256;
    private const int MaximumEvidenceBytes = 2048;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly byte[] Magic = "SBCM"u8.ToArray();
    private readonly List<CommissioningEvent> _events = [];

    public Guid SessionId { get; private set; }
    public CommissioningSourcePins SourcePins { get; private set; } =
        new(Guid.Empty, 0, 0, Guid.Empty, 0);
    public IReadOnlyList<CommissioningEvent> Events => _events.AsReadOnly();

    public VesselCommissioningEventLog()
    {
    }

    public VesselCommissioningEventLog(
        Guid sessionId,
        CommissioningSourcePins sourcePins,
        IEnumerable<CommissioningEvent> events)
    {
        ArgumentNullException.ThrowIfNull(sourcePins);
        ArgumentNullException.ThrowIfNull(events);
        var copy = events.ToList();
        Validate(sessionId, sourcePins, copy);
        SessionId = sessionId;
        SourcePins = sourcePins;
        _events.AddRange(copy);
    }

    public static VesselCommissioningEventLog FromSession(VesselCommissioningSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new VesselCommissioningEventLog(session.Id, session.SourcePins, session.Events);
    }

    /// <inheritdoc />
    public void Pack(IBinaryStream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Validate(SessionId, SourcePins, _events);

        var estimatedBytes = 4 + 2 + 2 + 36 + 36 + 4 + 4 + 36 + 4 + 4;
        foreach (var item in _events)
        {
            estimatedBytes = checked(estimatedBytes + 4 + 1 + 8 + 2 +
                StrictUtf8.GetByteCount(item.ActorId) + 1 +
                (item.EvidenceReference is null ? 0 : 2 + StrictUtf8.GetByteCount(item.EvidenceReference)));
        }
        if (estimatedBytes > MaximumPayloadBytes)
            throw new InvalidOperationException("Commissioning event log exceeds the 1 MiB format limit.");

        stream.Write(Magic);
        WriteUInt16(stream, FormatVersion);
        WriteUInt16(stream, 0);
        WriteGuid(stream, SessionId);
        WriteGuid(stream, SourcePins.ShipDesignId);
        WriteInt32(stream, SourcePins.ShipDesignRevision);
        WriteInt32(stream, SourcePins.PropulsionRevision);
        WriteGuid(stream, SourcePins.AssemblyDesignId);
        WriteInt32(stream, SourcePins.AssemblyDesignRevision);
        WriteUInt32(stream, checked((uint)_events.Count));

        foreach (var item in _events)
        {
            WriteInt32(stream, item.Sequence);
            stream.Write([GetTag(item.Kind)]);
            WriteInt64(stream, item.OccurredAt.UtcDateTime.Ticks);
            WriteString(stream, item.ActorId, MaximumActorBytes);
            stream.Write([item.EvidenceReference is null ? (byte)0 : (byte)1]);
            if (item.EvidenceReference is not null)
                WriteString(stream, item.EvidenceReference, MaximumEvidenceBytes);
        }
    }

    /// <inheritdoc />
    public void Unpack(IBinaryStream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // The format requires a bounded, seekable input so trailing bytes can be rejected.
        var initialPosition = stream.Position;
        var availableBytes = stream.Length - initialPosition;
        if (availableBytes < 0 || availableBytes > MaximumPayloadBytes)
            throw new InvalidDataException("Commissioning event log length is outside the supported range.");

        Span<byte> magic = stackalloc byte[4];
        stream.ReadExactly( magic);
        if (!magic.SequenceEqual(Magic))
            throw new InvalidDataException("Commissioning event log magic is invalid.");

        var version = ReadUInt16(stream);
        if (version != FormatVersion)
            throw new InvalidDataException($"Unsupported commissioning event log version {version}.");
        if (ReadUInt16(stream) != 0)
            throw new InvalidDataException("Reserved commissioning event log flags must be zero.");

        var sessionId = ReadGuid(stream);
        var pins = new CommissioningSourcePins(
            ReadGuid(stream),
            ReadInt32(stream),
            ReadInt32(stream),
            ReadGuid(stream),
            ReadInt32(stream));

        var eventCount = ReadUInt32(stream);
        if (eventCount is 0 or > MaximumEvents)
            throw new InvalidDataException("Commissioning event count is outside the supported range.");

        var events = new List<CommissioningEvent>(checked((int)eventCount));
        Span<byte> tag = stackalloc byte[1];
        Span<byte> evidenceFlag = stackalloc byte[1];
        for (var index = 0; index < eventCount; index++)
        {
            var sequence = ReadInt32(stream);
            stream.ReadExactly( tag);
            var kind = GetKind(tag[0]);
            var ticks = ReadInt64(stream);
            if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
                throw new InvalidDataException("Commissioning event timestamp is outside the valid UTC tick range.");
            var occurredAt = new DateTimeOffset(ticks, TimeSpan.Zero);
            var actorId = ReadString(stream, MaximumActorBytes);
            stream.ReadExactly( evidenceFlag);
            string? evidence = evidenceFlag[0] switch
            {
                0 => null,
                1 => ReadString(stream, MaximumEvidenceBytes),
                _ => throw new InvalidDataException("Commissioning evidence flag must be zero or one.")
            };
            events.Add(new CommissioningEvent(sequence, kind, occurredAt, actorId, evidence, pins));
        }

        if (stream.Position != stream.Length)
            throw new InvalidDataException("Trailing bytes are not permitted in commissioning event log version 1.");

        Validate(sessionId, pins, events);

        // Commit parsed values only after the entire payload and semantic sequence validate.
        SessionId = sessionId;
        SourcePins = pins;
        _events.Clear();
        _events.AddRange(events);
    }

    private static void Validate(Guid sessionId, CommissioningSourcePins pins, IReadOnlyList<CommissioningEvent> events)
    {
        if (sessionId == Guid.Empty || pins.ShipDesignId == Guid.Empty || pins.AssemblyDesignId == Guid.Empty ||
            pins.ShipDesignRevision <= 0 || pins.PropulsionRevision <= 0 || pins.AssemblyDesignRevision <= 0)
            throw new InvalidDataException("Commissioning session identity and all source revisions must be valid.");
        if (events.Count is 0 or > MaximumEvents)
            throw new InvalidDataException("Commissioning event count is outside the supported range.");

        if (events[0].Kind != CommissioningEventKind.SessionStarted)
            throw new InvalidDataException("The first commissioning event must be SessionStarted.");

        var state = CommissioningState.AwaitingCaptainDecision;
        var stationTransfer = false;
        var vesselTransfer = false;
        var stationRelease = false;
        var vesselRelease = false;

        for (var i = 0; i < events.Count; i++)
        {
            var item = events[i] ?? throw new InvalidDataException("Commissioning event cannot be null.");
            if (item.Sequence != i + 1)
                throw new InvalidDataException("Commissioning event sequence must be contiguous and start at one.");
            if (item.SourcePins != pins)
                throw new InvalidDataException("Every event must carry the session's exact source pins.");
            if (string.IsNullOrWhiteSpace(item.ActorId) ||
                StrictUtf8.GetByteCount(item.ActorId) is 0 or > MaximumActorBytes)
                throw new InvalidDataException("Commissioning actor identity is empty or exceeds its byte limit.");
            if (item.EvidenceReference is not null &&
                (string.IsNullOrWhiteSpace(item.EvidenceReference) ||
                 StrictUtf8.GetByteCount(item.EvidenceReference) is 0 or > MaximumEvidenceBytes))
                throw new InvalidDataException("Commissioning evidence reference is empty or exceeds its byte limit.");

            var requiresEvidence = item.Kind is
                CommissioningEventKind.StationPermissionGranted or
                CommissioningEventKind.StationPermissionDenied or
                CommissioningEventKind.CaptainOrderedClampAuthorityTransfer or
                CommissioningEventKind.StationAcceptedClampAuthorityTransfer or
                CommissioningEventKind.VesselAcceptedClampAuthorityTransfer or
                CommissioningEventKind.ClampAuthorityTransferRejected or
                CommissioningEventKind.CaptainOrderedClampRelease or
                CommissioningEventKind.StationAcknowledgedClampRelease or
                CommissioningEventKind.VesselAcknowledgedClampRelease or
                CommissioningEventKind.HelmExecutedDeparture;
            if (requiresEvidence != (item.EvidenceReference is not null))
                throw new InvalidDataException("Commissioning event evidence presence does not match its event kind.");

            switch (state)
            {
                case CommissioningState.AwaitingCaptainDecision when i == 0 && item.Kind == CommissioningEventKind.SessionStarted:
                    break;
                case CommissioningState.AwaitingCaptainDecision when item.Kind == CommissioningEventKind.CaptainApprovedCommissioning:
                    state = CommissioningState.AwaitingStationPermission;
                    break;
                case CommissioningState.AwaitingCaptainDecision when item.Kind == CommissioningEventKind.CaptainDeclinedCommissioning:
                    state = CommissioningState.Aborted;
                    break;
                case CommissioningState.AwaitingStationPermission when item.Kind == CommissioningEventKind.StationPermissionGranted:
                    state = CommissioningState.AwaitingCaptainTransferOrder;
                    break;
                case CommissioningState.AwaitingStationPermission when item.Kind == CommissioningEventKind.StationPermissionDenied:
                    state = CommissioningState.PermissionDenied;
                    break;
                case CommissioningState.AwaitingCaptainTransferOrder when item.Kind == CommissioningEventKind.CaptainOrderedClampAuthorityTransfer:
                    state = CommissioningState.AwaitingTransferAcknowledgements;
                    break;
                case CommissioningState.AwaitingTransferAcknowledgements when item.Kind == CommissioningEventKind.ClampAuthorityTransferRejected:
                    state = CommissioningState.TransferRejected;
                    break;
                case CommissioningState.AwaitingTransferAcknowledgements when item.Kind == CommissioningEventKind.StationAcceptedClampAuthorityTransfer && !stationTransfer:
                    stationTransfer = true;
                    if (vesselTransfer) state = CommissioningState.AwaitingCaptainReleaseOrder;
                    break;
                case CommissioningState.AwaitingTransferAcknowledgements when item.Kind == CommissioningEventKind.VesselAcceptedClampAuthorityTransfer && !vesselTransfer:
                    vesselTransfer = true;
                    if (stationTransfer) state = CommissioningState.AwaitingCaptainReleaseOrder;
                    break;
                case CommissioningState.AwaitingCaptainReleaseOrder when item.Kind == CommissioningEventKind.CaptainOrderedClampRelease:
                    state = CommissioningState.AwaitingClampReleaseAcknowledgements;
                    break;
                case CommissioningState.AwaitingClampReleaseAcknowledgements when item.Kind == CommissioningEventKind.StationAcknowledgedClampRelease && !stationRelease:
                    stationRelease = true;
                    if (vesselRelease) state = CommissioningState.ReadyForDeparture;
                    break;
                case CommissioningState.AwaitingClampReleaseAcknowledgements when item.Kind == CommissioningEventKind.VesselAcknowledgedClampRelease && !vesselRelease:
                    vesselRelease = true;
                    if (stationRelease) state = CommissioningState.ReadyForDeparture;
                    break;
                case CommissioningState.ReadyForDeparture when item.Kind == CommissioningEventKind.HelmExecutedDeparture:
                    state = CommissioningState.Departed;
                    break;
                default:
                    throw new InvalidDataException($"Event {item.Kind} is not valid after sequence {i}.");
            }
        }
    }

    private static byte GetTag(CommissioningEventKind kind) => kind switch
    {
        CommissioningEventKind.SessionStarted => 1,
        CommissioningEventKind.CaptainApprovedCommissioning => 2,
        CommissioningEventKind.CaptainDeclinedCommissioning => 3,
        CommissioningEventKind.StationPermissionGranted => 4,
        CommissioningEventKind.StationPermissionDenied => 5,
        CommissioningEventKind.CaptainOrderedClampAuthorityTransfer => 6,
        CommissioningEventKind.StationAcceptedClampAuthorityTransfer => 7,
        CommissioningEventKind.VesselAcceptedClampAuthorityTransfer => 8,
        CommissioningEventKind.ClampAuthorityTransferRejected => 9,
        CommissioningEventKind.CaptainOrderedClampRelease => 10,
        CommissioningEventKind.StationAcknowledgedClampRelease => 11,
        CommissioningEventKind.VesselAcknowledgedClampRelease => 12,
        CommissioningEventKind.HelmExecutedDeparture => 13,
        _ => throw new InvalidDataException($"Unknown commissioning event kind {kind}.")
    };

    private static CommissioningEventKind GetKind(byte tag) => tag switch
    {
        1 => CommissioningEventKind.SessionStarted,
        2 => CommissioningEventKind.CaptainApprovedCommissioning,
        3 => CommissioningEventKind.CaptainDeclinedCommissioning,
        4 => CommissioningEventKind.StationPermissionGranted,
        5 => CommissioningEventKind.StationPermissionDenied,
        6 => CommissioningEventKind.CaptainOrderedClampAuthorityTransfer,
        7 => CommissioningEventKind.StationAcceptedClampAuthorityTransfer,
        8 => CommissioningEventKind.VesselAcceptedClampAuthorityTransfer,
        9 => CommissioningEventKind.ClampAuthorityTransferRejected,
        10 => CommissioningEventKind.CaptainOrderedClampRelease,
        11 => CommissioningEventKind.StationAcknowledgedClampRelease,
        12 => CommissioningEventKind.VesselAcknowledgedClampRelease,
        13 => CommissioningEventKind.HelmExecutedDeparture,
        _ => throw new InvalidDataException($"Unknown commissioning event tag {tag}.")
    };

    private static void WriteGuid(IBinaryStream stream, Guid value)
    {
        Span<char> characters = stackalloc char[36];
        if (!value.TryFormat(characters, out var charactersWritten, "D") || charactersWritten != characters.Length)
            throw new InvalidOperationException("GUID could not be formatted in canonical D representation.");

        Span<byte> bytes = stackalloc byte[36];
        for (var index = 0; index < characters.Length; index++)
            bytes[index] = checked((byte)characters[index]);
        stream.Write(bytes);
    }

    private static Guid ReadGuid(IBinaryStream stream)
    {
        Span<byte> bytes = stackalloc byte[36];
        stream.ReadExactly(bytes);

        Span<char> characters = stackalloc char[36];
        for (var index = 0; index < bytes.Length; index++)
            characters[index] = (char)bytes[index];

        if (!Guid.TryParseExact(characters, "D", out var value))
            throw new InvalidDataException("GUID fields must use canonical lower-case D representation.");

        Span<char> canonical = stackalloc char[36];
        if (!value.TryFormat(canonical, out var canonicalLength, "D") ||
            canonicalLength != canonical.Length ||
            !canonical.SequenceEqual(characters))
            throw new InvalidDataException("GUID fields must use canonical lower-case D representation.");
        return value;
    }

    private static void WriteString(IBinaryStream stream, string value, int maximumBytes)
    {
        var byteCount = StrictUtf8.GetByteCount(value);
        if (byteCount is 0 || byteCount > maximumBytes)
            throw new InvalidDataException("Commissioning text field is outside its byte limit.");

        Span<byte> bytes = stackalloc byte[byteCount];
        var bytesWritten = StrictUtf8.GetBytes(value.AsSpan(), bytes);
        WriteUInt16(stream, checked((ushort)bytesWritten));
        stream.Write(bytes[..bytesWritten]);
    }

    private static string ReadString(IBinaryStream stream, int maximumBytes)
    {
        var length = ReadUInt16(stream);
        if (length is 0 || length > maximumBytes)
            throw new InvalidDataException("Commissioning text length is outside its byte limit.");
        Span<byte> bytes = stackalloc byte[length];
        stream.ReadExactly(bytes);
        try { return StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("Commissioning text is not valid UTF-8.", exception);
        }
    }

    private static void WriteUInt16(IBinaryStream stream, ushort value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static ushort ReadUInt16(IBinaryStream stream)
    {
        Span<byte> bytes = stackalloc byte[2];
        stream.ReadExactly( bytes);
        return BinaryPrimitives.ReadUInt16LittleEndian(bytes);
    }

    private static void WriteUInt32(IBinaryStream stream, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static uint ReadUInt32(IBinaryStream stream)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.ReadExactly( bytes);
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    }

    private static void WriteInt32(IBinaryStream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static int ReadInt32(IBinaryStream stream)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.ReadExactly( bytes);
        return BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    private static void WriteInt64(IBinaryStream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static long ReadInt64(IBinaryStream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly( bytes);
        return BinaryPrimitives.ReadInt64LittleEndian(bytes);
    }

}
