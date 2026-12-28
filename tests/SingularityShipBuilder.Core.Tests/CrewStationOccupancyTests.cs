using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Runtime;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class CrewStationOccupancyTests
{
    private static InteriorArrangement Arrangement() =>
        InteriorArrangement.Create(Guid.NewGuid(), 1,
            [new DeckDefinition("main", "Main Deck", "vessel-local", 2.4m)],
            [new CompartmentDefinition("bridge", "Bridge", "main", CompartmentPurpose.Bridge,
                [new("vessel-local", 0m, 0m), new("vessel-local", 4m, 0m),
                 new("vessel-local", 4m, 3m), new("vessel-local", 0m, 3m)], 2.2m)],
            stations:
            [
                new CrewStationDefinition("pilot", "Pilot station", CrewStationRole.Pilot,
                    "bridge", new("vessel-local", 1m, 1m), 3m, 1m),
                new CrewStationDefinition("engineering", "Engineering station", CrewStationRole.Engineering,
                    "bridge", new("vessel-local", 3m, 1m), 3m, 1m)
            ]);

    private static CrewStationAccessReceipt Access(InteriorArrangement arrangement,
        string crew = "crew-1", string station = "pilot", bool granted = true) =>
        new("physics-access-proof-1", crew, station, arrangement.Revision, granted);

    [Fact]
    public void OccupancyRequiresGrantedHostAccessEvidenceAndAdvancesRevision()
    {
        var arrangement = Arrangement();
        var created = CrewStationOccupancy.Create(arrangement);
        Assert.True(created.IsSuccess);

        var occupied = CrewStationOccupancy.Occupy(created.State!, arrangement, 1, Access(arrangement));

        Assert.True(occupied.IsSuccess);
        Assert.Equal(2, occupied.State!.Revision);
        Assert.Equal("crew-1", Assert.Single(occupied.State.Occupants).CrewMemberId);
    }

    [Fact]
    public void DeniedOrStaleAccessEvidenceCannotOccupyAStation()
    {
        var arrangement = Arrangement();
        var state = CrewStationOccupancy.Create(arrangement).State!;

        var denied = CrewStationOccupancy.Occupy(state, arrangement, 1, Access(arrangement, granted: false));
        var stale = CrewStationOccupancy.Occupy(state, arrangement, 1,
            Access(arrangement) with { ArrangementRevision = arrangement.Revision - 1 });

        Assert.Contains(denied.Issues, issue => issue.Code == "occupancy.access.denied");
        Assert.Contains(stale.Issues, issue => issue.Code == "occupancy.access.arrangement.stale");
        Assert.Equal(1, state.Revision);
        Assert.Empty(state.Occupants);
    }

    [Fact]
    public void StationAndCrewMemberCanEachHaveOnlyOneOccupancy()
    {
        var arrangement = Arrangement();
        var state = CrewStationOccupancy.Create(arrangement).State!;
        var first = CrewStationOccupancy.Occupy(state, arrangement, 1, Access(arrangement));
        Assert.True(first.IsSuccess);

        var competingCrew = CrewStationOccupancy.Occupy(first.State!, arrangement, 2,
            Access(arrangement, crew: "crew-2"));
        var sameCrewElsewhere = CrewStationOccupancy.Occupy(first.State!, arrangement, 2,
            Access(arrangement, station: "engineering"));

        Assert.Contains(competingCrew.Issues, issue => issue.Code == "occupancy.station.occupied");
        Assert.Contains(sameCrewElsewhere.Issues, issue => issue.Code == "occupancy.crew_member.already_occupying");
    }

    [Fact]
    public void StaleExpectedRevisionFailsWithoutMutatingSnapshot()
    {
        var arrangement = Arrangement();
        var state = CrewStationOccupancy.Create(arrangement).State!;

        var result = CrewStationOccupancy.Occupy(state, arrangement, 0, Access(arrangement));

        Assert.Contains(result.Issues, issue => issue.Code == "occupancy.revision.conflict");
        Assert.Empty(state.Occupants);
    }

    [Fact]
    public void OnlyTheOccupyingCrewMemberCanReleaseAStation()
    {
        var arrangement = Arrangement();
        var initial = CrewStationOccupancy.Create(arrangement).State!;
        var occupied = CrewStationOccupancy.Occupy(initial, arrangement, 1, Access(arrangement));
        var denied = CrewStationOccupancy.Release(occupied.State!, arrangement, 2, "crew-2", "pilot");
        var released = CrewStationOccupancy.Release(occupied.State!, arrangement, 2, "crew-1", "pilot");

        Assert.Contains(denied.Issues, issue => issue.Code == "occupancy.release.not_owner");
        Assert.True(released.IsSuccess);
        Assert.Equal(3, released.State!.Revision);
        Assert.Empty(released.State.Occupants);
    }

    [Fact]
    public void ArrangementRevisionChangeInvalidatesExistingOccupancySnapshot()
    {
        var arrangement = Arrangement();
        var state = CrewStationOccupancy.Create(arrangement).State!;
        var revised = arrangement.Revise(arrangement.Decks, arrangement.Compartments, arrangement.Openings);

        var result = CrewStationOccupancy.Occupy(state, revised, 1, Access(revised));

        Assert.Contains(result.Issues, issue => issue.Code == "occupancy.arrangement.stale");
    }
}
