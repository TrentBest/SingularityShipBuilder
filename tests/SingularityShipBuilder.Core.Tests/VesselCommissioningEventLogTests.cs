using SingularityShipBuilder.Core.Commissioning;
using SingularityShipBuilder.Core.Serialization;
using TheSingularityWorkshop.FSM_Serialization;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselCommissioningEventLogTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static VesselCommissioningSession CompleteSession(
        string captainActor = "captain-01",
        string transferEvidence = "order-transfer")
    {
        var ship = SingularityShipBuilder.Core.Domain.ShipDesign.Create("Scout-class codec fixture");
        var propulsion = SingularityShipBuilder.Core.Domain.PropulsionModel.Create(ship.Id, ship.Revision);
        var assembly = SingularityShipBuilder.Core.Assembly.AssemblyDesign.Create(
            "Scout assembly codec fixture",
            SingularityShipBuilder.Core.Assembly.AssemblyDesignKind.Vessel,
            "hull",
            [new("hull", "Hull", "hull", null, "hull.frame")]);
        using var commissioning = VesselCommissioningController.Start(
            ship, propulsion, assembly, Epoch);
        commissioning.RecordCaptainDecision(true, captainActor, Epoch.AddMinutes(1));
        commissioning.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        commissioning.OrderClampAuthorityTransfer(captainActor, transferEvidence, Epoch.AddMinutes(3));
        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, true, "station-control", "station-transfer-ack", Epoch.AddMinutes(4));
        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Vessel, true, "ship-control", "vessel-transfer-ack", Epoch.AddMinutes(5));
        commissioning.OrderClampRelease(captainActor, "order-release", Epoch.AddMinutes(6));
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Station, "station-control", "station-release", Epoch.AddMinutes(7));
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Vessel, "ship-control", "vessel-release", Epoch.AddMinutes(8));
        commissioning.RecordHelmDeparture("helm", "departure-execution-1", Epoch.AddMinutes(9));
        return commissioning.Session;
    }

    private static byte[] Pack(VesselCommissioningEventLog log)
    {
        using var stream = new MemoryBinaryStream();
        log.Pack(stream);
        return stream.ToArray();
    }

    [Fact]
    public void CompleteSessionRoundTripsAndStartsWithTheGoldenV1Header()
    {
        var session = CompleteSession();
        var log = VesselCommissioningEventLog.FromSession(session);

        var bytes = Pack(log);

        Assert.Equal(new byte[] { 0x53, 0x42, 0x43, 0x4D, 0x01, 0x00, 0x00, 0x00 }, bytes[..8]);
        var restored = new VesselCommissioningEventLog();
        using (var input = new MemoryBinaryStream(bytes))
            restored.Unpack(input);

        Assert.Equal(log.SessionId, restored.SessionId);
        Assert.Equal(log.SourcePins, restored.SourcePins);
        Assert.Equal(log.Events, restored.Events);
        Assert.Equal(CommissioningEventKind.HelmExecutedDeparture, restored.Events[^1].Kind);
    }

    [Fact]
    public void UnicodeActorAndEvidenceFieldsRoundTripAsStrictUtf8()
    {
        var log = VesselCommissioningEventLog.FromSession(
            CompleteSession(captainActor: "captain-Ω", transferEvidence: "order-🔧"));
        var bytes = Pack(log);
        var restored = new VesselCommissioningEventLog();

        using var input = new MemoryBinaryStream(bytes);
        restored.Unpack(input);

        Assert.Equal(log.Events, restored.Events);
    }

    [Fact]
    public void GuidFieldsRequireCanonicalLowercaseDRepresentation()
    {
        var source = VesselCommissioningEventLog.FromSession(CompleteSession());
        var fixedSessionId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var log = new VesselCommissioningEventLog(fixedSessionId, source.SourcePins, source.Events);
        var bytes = Pack(log);

        Assert.Equal(
            "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
            System.Text.Encoding.ASCII.GetString(bytes, 8, 36));

        bytes[8] = (byte)'A';
        using var input = new MemoryBinaryStream(bytes);
        Assert.Throws<InvalidDataException>(() => new VesselCommissioningEventLog().Unpack(input));
    }

    [Fact]
    public void PackingTheSameEventLogIsDeterministic()
    {
        var log = VesselCommissioningEventLog.FromSession(CompleteSession());

        Assert.Equal(Pack(log), Pack(log));
    }

    [Fact]
    public void EveryTruncatedPrefixIsRejectedWithoutMutatingTheReceiver()
    {
        var source = VesselCommissioningEventLog.FromSession(CompleteSession());
        var bytes = Pack(source);
        var receiver = VesselCommissioningEventLog.FromSession(CompleteSession());
        var originalId = receiver.SessionId;
        var originalEvents = receiver.Events.ToArray();

        for (var length = 0; length < bytes.Length; length++)
        {
            using var input = new MemoryBinaryStream(bytes[..length]);
            Assert.ThrowsAny<Exception>(() => receiver.Unpack(input));
            Assert.Equal(originalId, receiver.SessionId);
            Assert.Equal(originalEvents, receiver.Events);
        }
    }

    [Fact]
    public void UnpackSupportsRepeatedShortReadsThroughTheSharedStreamContract()
    {
        var log = VesselCommissioningEventLog.FromSession(CompleteSession());
        var bytes = Pack(log);
        var restored = new VesselCommissioningEventLog();

        using var input = new ShortReadBinaryStream(new MemoryBinaryStream(bytes), maximumRead: 3);
        restored.Unpack(input);

        Assert.Equal(log.SessionId, restored.SessionId);
        Assert.Equal(log.Events, restored.Events);
    }

    private sealed class ShortReadBinaryStream : IBinaryStream
    {
        private readonly IBinaryStream _inner;
        private readonly int _maximumRead;

        public ShortReadBinaryStream(IBinaryStream inner, int maximumRead)
        {
            _inner = inner;
            _maximumRead = maximumRead;
        }

        public bool CanRead => _inner.CanRead;
        public bool CanWrite => _inner.CanWrite;
        public long Position { get => _inner.Position; set => _inner.Position = value; }
        public long Length => _inner.Length;
        public int Read(Span<byte> buffer) => _inner.Read(buffer[..Math.Min(buffer.Length, _maximumRead)]);
        public void Write(ReadOnlySpan<byte> buffer) => _inner.Write(buffer);
        public void Flush() => _inner.Flush();
        public void Dispose() => _inner.Dispose();
    }

    [Fact]
    public void TrailingBytesAreRejectedWithoutMutatingTheReceiver()
    {
        var log = VesselCommissioningEventLog.FromSession(CompleteSession());
        var bytes = Pack(log).Concat(new byte[] { 0x00 }).ToArray();
        var receiver = VesselCommissioningEventLog.FromSession(CompleteSession());
        var originalId = receiver.SessionId;

        using var input = new MemoryBinaryStream(bytes);
        Assert.Throws<InvalidDataException>(() => receiver.Unpack(input));
        Assert.Equal(originalId, receiver.SessionId);
        Assert.Equal(10, receiver.Events.Count);
    }

    [Fact]
    public void UnknownEventTagsAreRejected()
    {
        var bytes = Pack(VesselCommissioningEventLog.FromSession(CompleteSession()));
        // Header is 132 bytes. The first record is 27 bytes for the "shipbuilder" actor.
        // The second record's kind tag follows its four-byte sequence field.
        bytes[132 + 27 + 4] = 0xFF;

        using var input = new MemoryBinaryStream(bytes);
        Assert.Throws<InvalidDataException>(() => new VesselCommissioningEventLog().Unpack(input));
    }

    [Fact]
    public void UnsupportedFormatVersionsAreRejected()
    {
        var bytes = Pack(VesselCommissioningEventLog.FromSession(CompleteSession()));
        bytes[4] = 0x02;

        using var input = new MemoryBinaryStream(bytes);
        Assert.Throws<InvalidDataException>(() => new VesselCommissioningEventLog().Unpack(input));
    }
}
