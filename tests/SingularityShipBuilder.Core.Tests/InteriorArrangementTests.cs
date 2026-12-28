using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class InteriorArrangementTests
{
    private static DeckDefinition MainDeck() => new("main", "Main Deck", "vessel-local", 2.4m);

    private static CompartmentDefinition Cabin(string id, decimal xOffset = 0m) =>
        new(id, "Cabin", "main", CompartmentPurpose.Accommodation,
            [
                new("vessel-local", xOffset, 0m),
                new("vessel-local", xOffset + 3m, 0m),
                new("vessel-local", xOffset + 3m, 2m),
                new("vessel-local", xOffset, 2m)
            ], 2.1m);

    [Fact]
    public void DeckCollisionProfileRequiresExplicitPositiveConstructionDimensions()
    {
        var validDeck = MainDeck() with
        {
            CollisionProfile = new DeckCollisionProfile(0.08m, 0.12m, 0.10m)
        };
        var invalidDeck = MainDeck() with
        {
            CollisionProfile = new DeckCollisionProfile(0m, -0.1m, 0.10m)
        };

        Assert.True(InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [validDeck])).IsValid);
        Assert.Contains(InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [invalidDeck])).Issues,
            issue => issue.Code == "arrangement.deck.collision_profile.dimensions.invalid");
    }

    [Fact]
    public void LegacyDeckWithoutCollisionProfileRemainsValidDesignData()
    {
        Assert.True(InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()])).IsValid);
    }

    [Fact]
    public void ValidDeckCompartmentsAndAccessOpeningAreAccepted()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 3,
            [MainDeck()],
            [Cabin("port"), Cabin("starboard", 3m)],
            [new("door-1", "Connecting door", OpeningKind.Door, "vessel-local",
                3m, 1m, 2.4m, 0.8m, 1.9m, "port", "starboard")]);

        var result = InteriorArrangementValidator.Validate(arrangement);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingDeckAndInvalidSpaceDimensionsAreReported()
    {
        var invalid = new CompartmentDefinition("missing-deck", "Invalid", "absent",
            CompartmentPurpose.Machinery, [new("vessel-local", 0m, 0m)], 0m);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [invalid]);

        var result = InteriorArrangementValidator.Validate(arrangement);

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.deck.missing");
        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.height.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.boundary.invalid");
    }

    [Fact]
    public void OpeningMustReferenceExistingDistinctEndpoints()
    {
        var opening = new CompartmentOpening("hatch", "Hatch", OpeningKind.Hatch,
            "vessel-local", 1m, 1m, 4m, 0.7m, 1m, "port", "absent");
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port")], [opening]);

        var result = InteriorArrangementValidator.Validate(arrangement);

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.opening.to.missing");
    }

    [Fact]
    public void OpeningMustUseConnectedDeckCoordinateSpace()
    {
        var otherDeck = new DeckDefinition("upper", "Upper Deck", "upper-local", 5m);
        var opening = new CompartmentOpening("stair", "Deck stair", OpeningKind.Stair,
            "vessel-local", 1m, 1m, 4m, 0.8m, 2m, "upper-room", null);
        var upperRoom = new CompartmentDefinition("upper-room", "Upper Room", "upper",
            CompartmentPurpose.Accommodation,
            [
                new("upper-local", 0m, 0m),
                new("upper-local", 2m, 0m),
                new("upper-local", 2m, 2m)
            ], 2m);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck(), otherDeck], [upperRoom], [opening]);

        var result = InteriorArrangementValidator.Validate(arrangement);

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.opening.frame.mismatch");
    }

    [Fact]
    public void RevisionRetainsVesselIdentityAndAdvancesArrangementRevision()
    {
        var vesselId = Guid.NewGuid();
        var original = InteriorArrangement.Create(vesselId, 2, [MainDeck()], [Cabin("port")]);
        var revised = original.Revise([MainDeck()], [Cabin("port"), Cabin("starboard", 3m)], []);

        Assert.Equal(vesselId, revised.VesselDesignId);
        Assert.Equal(2, revised.VesselDesignRevision);
        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Single(original.Compartments);
        Assert.Equal(2, revised.Compartments.Count);
    }

    [Fact]
    public void FloorBoundaryMustHaveAreaAndMustNotSelfIntersect()
    {
        var zeroArea = new CompartmentDefinition("flat", "Flat", "main",
            CompartmentPurpose.Storage,
            [new("vessel-local", 0m, 0m), new("vessel-local", 1m, 0m), new("vessel-local", 2m, 0m)], 2m);
        var bowTie = new CompartmentDefinition("crossed", "Crossed", "main",
            CompartmentPurpose.Storage,
            [new("vessel-local", 0m, 0m), new("vessel-local", 2m, 2m),
             new("vessel-local", 0m, 2m), new("vessel-local", 2m, 0m)], 2m);
        var result = InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()], [zeroArea, bowTie]));

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.boundary.area.zero");
        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.boundary.self_intersection");
    }

    [Fact]
    public void CompartmentsMayShareAnEdgeButMayNotOverlapInTheirInteriors()
    {
        var overlapping = Cabin("overlap", 2m);
        var result = InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()], [Cabin("port"), overlapping]));

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.compartment.overlap");
    }

    [Fact]
    public void OpeningMustBeAnchoredToConnectedCompartmentBoundary()
    {
        var opening = new CompartmentOpening("door", "Door", OpeningKind.Door,
            "vessel-local", 1m, 1m, 2.4m, 0.8m, 1.9m, "port", null);
        var result = InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()], [Cabin("port")], [opening]));

        Assert.Contains(result.Issues, issue => issue.Code == "arrangement.opening.boundary.mismatch");
    }

    [Fact]
    public void ConnectivityAnalysisFindsCompartmentsReachableFromExterior()
    {
        var openings = new[]
        {
            new CompartmentOpening("outside", "Exterior door", OpeningKind.Door,
                "vessel-local", 0m, 1m, 2.4m, 0.9m, 2m, null, "port"),
            new CompartmentOpening("inside", "Internal door", OpeningKind.Door,
                "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "port", "starboard")
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port"), Cabin("starboard", 3m), Cabin("isolated", 8m)], openings);

        var result = CompartmentConnectivityAnalyzer.Analyze(arrangement);

        Assert.True(result.IsArrangementValid);
        Assert.Equal(new[] { "port", "starboard" }, result.TopologicallyConnectedToExterior.Order().ToArray());
        Assert.Equal(new[] { "isolated" }, result.NotConnectedToExterior);
    }

    [Fact]
    public void ConnectivityAnalysisTreatsOpeningDirectionAsNonDirectional()
    {
        var openings = new[]
        {
            new CompartmentOpening("outside", "Exterior hatch", OpeningKind.Hatch,
                "vessel-local", 0m, 1m, 2.4m, 0.8m, 1m, "port", null),
            new CompartmentOpening("inside", "Internal passage", OpeningKind.Passage,
                "vessel-local", 3m, 1m, 2.4m, 1m, 2m, "starboard", "port")
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port"), Cabin("starboard", 3m)], openings);

        var result = CompartmentConnectivityAnalyzer.Analyze(arrangement);

        Assert.Empty(result.NotConnectedToExterior);
    }

    [Fact]
    public void ArrangementMustTargetTheExactVesselDesignIdentityAndRevision()
    {
        var design = ShipDesign.Create("Test vessel");
        var arrangement = InteriorArrangement.Create(design.Id, design.Revision, [MainDeck()], [Cabin("port")]);

        Assert.True(InteriorArrangementValidator.Validate(design, arrangement).IsValid);
        Assert.Contains(
            InteriorArrangementValidator.Validate(design with { Id = Guid.NewGuid() }, arrangement).Issues,
            issue => issue.Code == "arrangement.design.identity.mismatch");
        Assert.Contains(
            InteriorArrangementValidator.Validate(design.Revise([]), arrangement).Issues,
            issue => issue.Code == "arrangement.design.revision.mismatch");
    }

    [Fact]
    public void GuiProjectionUsesWorkshopSemanticTreeAndStableDomainIds()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 2,
            [MainDeck()], [Cabin("port")]);

        var root = InteriorArrangementGuiProjection.Build(arrangement);

        Assert.Equal("Column", root.Kind);
        Assert.Equal($"arrangement-{arrangement.VesselDesignId:N}-1", root.Id);
        var deck = root.Children.Single(node => node.Id == "deck-main");
        var compartment = deck.Children.Single(node => node.Id == "compartment-port");
        Assert.Contains(compartment.Children, node => node.Id == "compartment-boundary-port");
        Assert.Contains(root.Children, node => node.Id == "arrangement-validation");
        Assert.Contains(root.Children, node => node.Id == "arrangement-connectivity");
    } 
    [Fact]
    public void CrewStationsMustBeLocatedInsideTheirReferencedCompartment()
    {
        var pilot = new CrewStationDefinition("pilot-seat", "Pilot station", CrewStationRole.Pilot,
            "bridge", new ArrangementPoint("vessel-local", 1.5m, 1m), 3m, 1.2m);
        var valid = InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()],
            [Cabin("bridge")], stations: [pilot]);

        Assert.True(InteriorArrangementValidator.Validate(valid).IsValid);

        var outside = pilot with { Position = new ArrangementPoint("vessel-local", 8m, 8m) };
        var invalid = valid.Revise([MainDeck()], [Cabin("bridge")], [], [outside]);
        Assert.Contains(InteriorArrangementValidator.Validate(invalid).Issues,
            issue => issue.Code == "arrangement.station.position.outside_compartment");
    }

    [Fact]
    public void CrewStationMustReferenceACompartmentAndUseItsCoordinateFrame()
    {
        var station = new CrewStationDefinition("engineering-console", "Engineering console",
            CrewStationRole.Engineering, "missing",
            new ArrangementPoint("wrong-frame", 1m, 1m), 3m, 0m);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()],
            [Cabin("bridge")], stations: [station]);

        var issues = InteriorArrangementValidator.Validate(arrangement).Issues;

        Assert.Contains(issues, issue => issue.Code == "arrangement.station.compartment.missing");
        Assert.Contains(issues, issue => issue.Code == "arrangement.station.interaction_radius.invalid");
    }

    [Fact]
    public void ArrangementRevisionPreservesStationsUnlessExplicitlyReplaced()
    {
        var pilot = new CrewStationDefinition("pilot-seat", "Pilot station", CrewStationRole.Pilot,
            "bridge", new ArrangementPoint("vessel-local", 1.5m, 1m), 3m, 1.2m);
        var original = InteriorArrangement.Create(Guid.NewGuid(), 1, [MainDeck()],
            [Cabin("bridge")], stations: [pilot]);

        var revised = original.Revise([MainDeck()], [Cabin("bridge")], []);

        Assert.Single(revised.Stations);
        Assert.Equal("pilot-seat", revised.Stations[0].Id);
    }

    [Fact]
    public void OpeningCanPinItsExactBoundaryEdgeForEachConnectedCompartment()
    {
        var opening = new CompartmentOpening("door", "Connecting door", OpeningKind.Door,
            "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "port", "starboard")
        {
            FromBoundaryEdgeIndex = 1,
            ToBoundaryEdgeIndex = 3
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port"), Cabin("starboard", 3m)], [opening]);

        Assert.True(InteriorArrangementValidator.Validate(arrangement).IsValid);

        var wrongFromEdge = opening with { FromBoundaryEdgeIndex = 0 };
        var wrongFrom = arrangement.Revise([MainDeck()],
            [Cabin("port"), Cabin("starboard", 3m)], [wrongFromEdge]);
        Assert.Contains(InteriorArrangementValidator.Validate(wrongFrom).Issues,
            issue => issue.Code == "arrangement.opening.from.edge.mismatch");

        var invalidToEdge = opening with { ToBoundaryEdgeIndex = 4 };
        var wrongTo = arrangement.Revise([MainDeck()],
            [Cabin("port"), Cabin("starboard", 3m)], [invalidToEdge]);
        Assert.Contains(InteriorArrangementValidator.Validate(wrongTo).Issues,
            issue => issue.Code == "arrangement.opening.to.edge.index.invalid");
    }

    [Fact]
    public void PinnedOpeningClearWidthMustFitWithinTheSelectedBoundaryEdge()
    {
        var centered = new CompartmentOpening("door", "Door", OpeningKind.Door,
            "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "port", null)
        {
            FromBoundaryEdgeIndex = 1
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port")], [centered]);

        Assert.True(InteriorArrangementValidator.Validate(arrangement).IsValid);

        var tooCloseToCorner = centered with { Y = 0.2m };
        var cornerArrangement = arrangement.Revise([MainDeck()], [Cabin("port")], [tooCloseToCorner]);
        Assert.Contains(InteriorArrangementValidator.Validate(cornerArrangement).Issues,
            issue => issue.Code == "arrangement.opening.from.edge.width.exceeds");

        var widerThanEdge = centered with { ClearWidthMeters = 2.1m };
        var wideArrangement = arrangement.Revise([MainDeck()], [Cabin("port")], [widerThanEdge]);
        Assert.Contains(InteriorArrangementValidator.Validate(wideArrangement).Issues,
            issue => issue.Code == "arrangement.opening.from.edge.width.exceeds");
    }

    [Fact]
    public void ExteriorOpeningCannotDeclareAnEdgeForItsExteriorEndpoint()
    {
        var opening = new CompartmentOpening("airlock", "Airlock hatch", OpeningKind.Hatch,
            "vessel-local", 0m, 1m, 2.4m, 0.8m, 1.9m, null, "port")
        {
            FromBoundaryEdgeIndex = 0
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [MainDeck()], [Cabin("port")], [opening]);

        Assert.Contains(InteriorArrangementValidator.Validate(arrangement).Issues,
            issue => issue.Code == "arrangement.opening.from.edge.endpoint_missing");
    }

    [Fact]
    public void DeckPhysicsFrameMapsPlanAxesAndElevationIntoExplicitWorldFrame()
    {
        var frame = new DeckPhysicsFrame("vessel-local", 100m, -20m,
            DeckPlanAxisDirection.PositiveZ, DeckPlanAxisDirection.NegativeX)
        {
            PlanUnitsToMetres = 1m
        };
        var point = frame.ToPhysicsPoint(new ArrangementPoint("vessel-local", 3m, 4m), 2.4m);

        Assert.Equal(new PhysicsFramePoint(96m, 2.4m, -17m), point);
    }

    [Fact]
    public void DeckPhysicsFrameRejectsPointsFromAnotherCoordinateSpace()
    {
        var frame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
            DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
        {
            PlanUnitsToMetres = 1m
        };

        Assert.Throws<ArgumentException>(() =>
            frame.ToPhysicsPoint(new ArrangementPoint("other-space", 1m, 2m), 0m));
    }


    [Fact]
    public void DeckPhysicsFrameAppliesExplicitPlanUnitScale()
    {
        var frame = new DeckPhysicsFrame("vessel-local", 10m, 20m,
            DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
        {
            PlanUnitsToMetres = 0.5m
        };
        var point = frame.ToPhysicsPoint(new ArrangementPoint("vessel-local", 6m, 8m), 2.4m);
        Assert.Equal(new PhysicsFramePoint(13m, 2.4m, 24m), point);
    }

    [Theory]
    [InlineData(DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ, 2, 2)]
    [InlineData(DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.NegativeZ, 2, -2)]
    [InlineData(DeckPlanAxisDirection.NegativeX, DeckPlanAxisDirection.PositiveZ, -2, 2)]
    [InlineData(DeckPlanAxisDirection.NegativeX, DeckPlanAxisDirection.NegativeZ, -2, -2)]
    [InlineData(DeckPlanAxisDirection.PositiveZ, DeckPlanAxisDirection.PositiveX, 2, 2)]
    [InlineData(DeckPlanAxisDirection.PositiveZ, DeckPlanAxisDirection.NegativeX, -2, 2)]
    [InlineData(DeckPlanAxisDirection.NegativeZ, DeckPlanAxisDirection.PositiveX, 2, -2)]
    [InlineData(DeckPlanAxisDirection.NegativeZ, DeckPlanAxisDirection.NegativeX, -2, -2)]
    public void DeckPhysicsFrameMapsAllCardinalOrientationsAndReflections(
        DeckPlanAxisDirection planXAxis,
        DeckPlanAxisDirection planYAxis,
        int expectedWorldX,
        int expectedWorldZ)
    {
        var frame = new DeckPhysicsFrame("vessel-local", 0m, 0m, planXAxis, planYAxis)
        {
            PlanUnitsToMetres = 1m
        };

        var point = frame.ToPhysicsPoint(new ArrangementPoint("vessel-local", 2m, 2m), 2.4m);

        Assert.Equal(new PhysicsFramePoint(expectedWorldX, 2.4m, expectedWorldZ), point);
    }

    [Fact]
    public void DeckPhysicsFrameRequiresPositiveExplicitPlanUnitScale()
    {
        var frame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
            DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ);
        var point = new ArrangementPoint("vessel-local", 1m, 2m);
        Assert.Throws<InvalidOperationException>(() => frame.ToPhysicsPoint(point, 0m));
        Assert.Throws<InvalidOperationException>(() =>
            (frame with { PlanUnitsToMetres = 0m }).ToPhysicsPoint(point, 0m));
        Assert.Throws<InvalidOperationException>(() =>
            (frame with { PlanUnitsToMetres = -1m }).ToPhysicsPoint(point, 0m));
    }

    [Fact]
    public void ArrangementRequiresDeckPhysicsFrameToMatchPlanSpaceAndUseOrthogonalAxes()
    {
        var mismatched = MainDeck() with
        {
            PhysicsFrame = new DeckPhysicsFrame("other-space", 0m, 0m,
                DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
            {
                PlanUnitsToMetres = 1m
            }
        };
        var nonOrthogonal = MainDeck() with
        {
            PhysicsFrame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
                DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.NegativeX)
            {
                PlanUnitsToMetres = 1m
            }
        };

        var mismatchIssues = InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [mismatched])).Issues;
        var axisIssues = InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [nonOrthogonal])).Issues;

        Assert.Contains(mismatchIssues,
            issue => issue.Code == "arrangement.deck.physics_frame.coordinate_space_mismatch");
        Assert.Contains(axisIssues,
            issue => issue.Code == "arrangement.deck.physics_frame.axes.not_orthogonal");

        var missingScale = MainDeck() with
        {
            PhysicsFrame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
                DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
        };
        var invalidScale = MainDeck() with
        {
            PhysicsFrame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
                DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
            {
                PlanUnitsToMetres = 0m
            }
        };
        Assert.Contains(InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [missingScale])).Issues,
            issue => issue.Code == "arrangement.deck.physics_frame.scale.invalid");
        Assert.Contains(InteriorArrangementValidator.Validate(
            InteriorArrangement.Create(Guid.NewGuid(), 1, [invalidScale])).Issues,
            issue => issue.Code == "arrangement.deck.physics_frame.scale.invalid");
    }

}
