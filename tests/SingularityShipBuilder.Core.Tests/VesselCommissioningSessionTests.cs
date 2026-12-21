using SingularityShipBuilder.Core.Assembly;
using SingularityShipBuilder.Core.Commissioning;
using SingularityShipBuilder.Core.Domain;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselCommissioningSessionTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static VesselCommissioningSession Start()
    {
        var ship = ShipDesign.Create("Scout-class fixture");
        var propulsion = PropulsionModel.Create(ship.Id, ship.Revision);
        var assembly = AssemblyDesign.Create(
            "Scout assembly fixture",
            AssemblyDesignKind.Vessel,
            "hull",
            [new("hull", "Hull", "hull", null, "hull.frame")]);
        return VesselCommissioningSession.Start(ship, propulsion, assembly, Epoch);
    }

    [Fact]
    public void SuccessfulDepartureRequiresCaptainOrdersAndBothSidesOfEachHandoff()
    {
        var session = Start();

        Assert.Equal(CommissioningState.AwaitingCaptainDecision, session.State);
        session.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));
        Assert.Equal(CommissioningState.AwaitingStationPermission, session.State);

        session.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        Assert.Equal(CommissioningState.AwaitingCaptainTransferOrder, session.State);
        Assert.Throws<InvalidOperationException>(() =>
            session.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3)));

        session.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3));
        session.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, true, "station-control", "station-transfer-ack", Epoch.AddMinutes(4));
        Assert.Equal(CommissioningState.AwaitingTransferAcknowledgements, session.State);
        session.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Vessel, true, "ship-control", "vessel-transfer-ack", Epoch.AddMinutes(5));
        Assert.Equal(CommissioningState.AwaitingCaptainReleaseOrder, session.State);

        session.OrderClampRelease("captain-01", "order-release", Epoch.AddMinutes(6));
        session.AcknowledgeClampRelease(
            ClampAuthorityParty.Station, "station-control", "station-release", Epoch.AddMinutes(7));
        Assert.Equal(CommissioningState.AwaitingClampReleaseAcknowledgements, session.State);
        session.AcknowledgeClampRelease(
            ClampAuthorityParty.Vessel, "ship-control", "vessel-release", Epoch.AddMinutes(8));
        Assert.Equal(CommissioningState.ReadyForDeparture, session.State);

        session.RecordHelmDeparture("helm", "departure-execution-1", Epoch.AddMinutes(9));

        Assert.Equal(CommissioningState.Departed, session.State);
        Assert.Equal(13, session.Events.Count);
        Assert.Equal(Enumerable.Range(1, session.Events.Count), session.Events.Select(item => item.Sequence));
        Assert.All(session.Events, item => Assert.Equal(session.SourcePins, item.SourcePins));
        Assert.Equal(CommissioningEventKind.CaptainOrderedClampRelease,
            session.Events.Single(item => item.Kind == CommissioningEventKind.CaptainOrderedClampRelease).Kind);
    }

    [Fact]
    public void CaptainCanDeclineAndNoLaterCommandCanAdvanceTheSession()
    {
        var session = Start();

        session.RecordCaptainDecision(false, "captain-01", Epoch.AddMinutes(1));

        Assert.Equal(CommissioningState.Aborted, session.State);
        Assert.Throws<InvalidOperationException>(() =>
            session.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2)));
        Assert.Equal(2, session.Events.Count);
    }

    [Fact]
    public void StationDenialStopsTheTransferBeforeCaptainCanOrderIt()
    {
        var session = Start();
        session.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));

        session.RecordStationPermission(false, "station-control", "denial-42", Epoch.AddMinutes(2));

        Assert.Equal(CommissioningState.PermissionDenied, session.State);
        Assert.Throws<InvalidOperationException>(() =>
            session.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3)));
    }

    [Fact]
    public void RejectedTransferCannotBeFollowedByClampRelease()
    {
        var session = Start();
        session.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));
        session.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        session.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3));

        session.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, false, "station-control", "transfer-rejected", Epoch.AddMinutes(4));

        Assert.Equal(CommissioningState.TransferRejected, session.State);
        Assert.Throws<InvalidOperationException>(() =>
            session.OrderClampRelease("captain-01", "order-release", Epoch.AddMinutes(5)));
    }

    [Fact]
    public void StartRejectsPropulsionPinnedToAnotherShipRevision()
    {
        var ship = ShipDesign.Create("Scout-class fixture");
        var stalePropulsion = PropulsionModel.Create(ship.Id, ship.Revision + 1);
        var assembly = AssemblyDesign.Create(
            "Scout assembly fixture",
            AssemblyDesignKind.Vessel,
            "hull",
            [new("hull", "Hull", "hull", null, "hull.frame")]);

        Assert.Throws<InvalidOperationException>(() =>
            VesselCommissioningSession.Start(ship, stalePropulsion, assembly, Epoch));
    }
}
