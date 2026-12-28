using SingularityShipBuilder.Core.Assembly;
using SingularityShipBuilder.Core.Commissioning;
using SingularityShipBuilder.Core.Domain;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselCommissioningSessionTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static VesselCommissioningController Start()
    {
        var ship = ShipDesign.Create("Scout-class fixture");
        var propulsion = PropulsionModel.Create(ship.Id, ship.Revision);
        var assembly = AssemblyDesign.Create(
            "Scout assembly fixture",
            AssemblyDesignKind.Vessel,
            "hull",
            [new("hull", "Hull", "hull", null, "hull.frame")]);
        return VesselCommissioningController.Start(ship, propulsion, assembly, Epoch);
    }

    [Fact]
    public void SuccessfulDepartureRequiresCaptainOrdersAndBothSidesOfEachHandoff()
    {
        using var commissioning = Start();

        Assert.Equal(CommissioningState.AwaitingCaptainDecision, commissioning.State);
        commissioning.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));
        Assert.Equal(CommissioningState.AwaitingStationPermission, commissioning.State);
        Assert.Throws<InvalidOperationException>(() =>
            commissioning.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(2)));

        commissioning.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        Assert.Equal(CommissioningState.AwaitingCaptainTransferOrder, commissioning.State);
        commissioning.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3));
        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, true, "station-control", "station-transfer-ack", Epoch.AddMinutes(4));
        Assert.Equal(CommissioningState.AwaitingVesselTransferAcknowledgement, commissioning.State);
        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Vessel, true, "ship-control", "vessel-transfer-ack", Epoch.AddMinutes(5));
        Assert.Equal(CommissioningState.AwaitingCaptainReleaseOrder, commissioning.State);

        commissioning.OrderClampRelease("captain-01", "order-release", Epoch.AddMinutes(6));
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Station, "station-control", "station-release", Epoch.AddMinutes(7));
        Assert.Equal(CommissioningState.AwaitingVesselReleaseAcknowledgement, commissioning.State);
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Vessel, "ship-control", "vessel-release", Epoch.AddMinutes(8));
        Assert.Equal(CommissioningState.ReadyForDeparture, commissioning.State);

        commissioning.RecordHelmDeparture("helm", "departure-execution-1", Epoch.AddMinutes(9));

        Assert.Equal(CommissioningState.Departed, commissioning.State);
        Assert.Equal(10, commissioning.Events.Count);
        Assert.Equal(Enumerable.Range(1, commissioning.Events.Count), commissioning.Events.Select(item => item.Sequence));
        Assert.All(commissioning.Events, item => Assert.Equal(commissioning.Session.SourcePins, item.SourcePins));
        Assert.Equal(CommissioningEventKind.CaptainOrderedClampRelease,
            commissioning.Events.Single(item => item.Kind == CommissioningEventKind.CaptainOrderedClampRelease).Kind);
    }

    [Fact]
    public void IndependentAcknowledgementsCanArriveInTheOppositeOrder()
    {
        using var commissioning = Start();
        commissioning.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));
        commissioning.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        commissioning.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3));

        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Vessel, true, "ship-control", "vessel-transfer-ack", Epoch.AddMinutes(4));
        Assert.Equal(CommissioningState.AwaitingStationTransferAcknowledgement, commissioning.State);
        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, true, "station-control", "station-transfer-ack", Epoch.AddMinutes(5));
        Assert.Equal(CommissioningState.AwaitingCaptainReleaseOrder, commissioning.State);

        commissioning.OrderClampRelease("captain-01", "order-release", Epoch.AddMinutes(6));
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Vessel, "ship-control", "vessel-release", Epoch.AddMinutes(7));
        Assert.Equal(CommissioningState.AwaitingStationReleaseAcknowledgement, commissioning.State);
        commissioning.AcknowledgeClampRelease(
            ClampAuthorityParty.Station, "station-control", "station-release", Epoch.AddMinutes(8));
        Assert.Equal(CommissioningState.ReadyForDeparture, commissioning.State);
    }

    [Fact]
    public void CaptainCanDeclineAndNoLaterCommandCanAdvanceTheSession()
    {
        using var commissioning = Start();
        commissioning.RecordCaptainDecision(false, "captain-01", Epoch.AddMinutes(1));

        Assert.Equal(CommissioningState.Aborted, commissioning.State);
        Assert.Throws<InvalidOperationException>(() =>
            commissioning.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2)));
        Assert.Equal(2, commissioning.Events.Count);
    }

    [Fact]
    public void StationDenialStopsTheTransferBeforeCaptainCanOrderIt()
    {
        using var commissioning = Start();
        commissioning.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));

        commissioning.RecordStationPermission(false, "station-control", "denial-42", Epoch.AddMinutes(2));

        Assert.Equal(CommissioningState.PermissionDenied, commissioning.State);
        Assert.Throws<InvalidOperationException>(() =>
            commissioning.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3)));
    }

    [Fact]
    public void RejectedTransferCannotBeFollowedByClampRelease()
    {
        using var commissioning = Start();
        commissioning.RecordCaptainDecision(true, "captain-01", Epoch.AddMinutes(1));
        commissioning.RecordStationPermission(true, "station-control", "permission-42", Epoch.AddMinutes(2));
        commissioning.OrderClampAuthorityTransfer("captain-01", "order-transfer", Epoch.AddMinutes(3));

        commissioning.AcknowledgeClampAuthorityTransfer(
            ClampAuthorityParty.Station, false, "station-control", "transfer-rejected", Epoch.AddMinutes(4));

        Assert.Equal(CommissioningState.TransferRejected, commissioning.State);
        Assert.Throws<InvalidOperationException>(() =>
            commissioning.OrderClampRelease("captain-01", "order-release", Epoch.AddMinutes(5)));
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
            VesselCommissioningController.Start(ship, stalePropulsion, assembly, Epoch));
    }

    [Fact]
    public void CommandsAdvanceOnlyTheirOwnCommissioningSession()
    {
        using var first = Start();
        using var second = Start();

        first.RecordCaptainDecision(true, "captain-first", Epoch.AddMinutes(1));

        Assert.Equal(CommissioningState.AwaitingStationPermission, first.State);
        Assert.Equal(CommissioningState.AwaitingCaptainDecision, second.State);
        Assert.Equal(2, first.Events.Count);
        Assert.Single(second.Events);

        second.RecordCaptainDecision(false, "captain-second", Epoch.AddMinutes(1));

        Assert.Equal(CommissioningState.AwaitingStationPermission, first.State);
        Assert.Equal(CommissioningState.Aborted, second.State);
        Assert.Equal(2, first.Events.Count);
        Assert.Equal(2, second.Events.Count);
    }

}
