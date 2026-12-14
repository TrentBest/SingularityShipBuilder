namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Source-pinned candidate identity hierarchy for raWWar Starbase 01.
/// No presentation component IDs, dimensions, transforms, interfaces or engineering
/// properties are imported because the source manifest does not author those facts.
/// </summary>
public static class Starbase01CandidateSeed
{
    public const string SourceRepository = "TrentBest/raWWar";
    public const string SourcePath = "data/starbase-01.json";
    public const string SourceCommit = "b31033b0b484c282bfd0f0dabaf113af71a39498";

    public static AssemblyDesign Create()
    {
        const string root = "station.starbase-01";
        var modules = new[]
        {
            new AssemblyModule(root, "Starbase 01", "orbital-installation", null,
                "frame.station.starbase-01"),
            new AssemblyModule("station.starbase-01.habitat-ring", "Habitat ring", "habitat-ring", root,
                "frame.station.starbase-01.habitat-ring"),
            new AssemblyModule("station.starbase-01.service-spine", "Service spine", "service-spine", root,
                "frame.station.starbase-01.service-spine"),
            new AssemblyModule("station.starbase-01.docking-berth-01", "Docking berth 01", "docking-berth", root,
                "frame.station.starbase-01.docking-berth-01"),
            new AssemblyModule("station.starbase-01.docking-berth-02", "Docking berth 02", "docking-berth", root,
                "frame.station.starbase-01.docking-berth-02"),
            new AssemblyModule("station.starbase-01.docking-berth-03", "Docking berth 03", "docking-berth", root,
                "frame.station.starbase-01.docking-berth-03"),
            new AssemblyModule("station.starbase-01.docking-berth-04", "Docking berth 04", "docking-berth", root,
                "frame.station.starbase-01.docking-berth-04"),
            new AssemblyModule("station.hangar-bay-01", "Hangar bay 01", "hangar-bay", root,
                "frame.station.hangar-bay-01"),
            new AssemblyModule("station.starbase-01.industrial-module-port", "Port industrial module", "industrial-module", root,
                "frame.station.starbase-01.industrial-module-port"),
            new AssemblyModule("station.starbase-01.industrial-module-starboard", "Starboard industrial module", "industrial-module", root,
                "frame.station.starbase-01.industrial-module-starboard"),
            new AssemblyModule("station.starbase-01.solar-wing-port", "Port solar wing", "solar-wing", root,
                "frame.station.starbase-01.solar-wing-port"),
            new AssemblyModule("station.starbase-01.solar-wing-starboard", "Starboard solar wing", "solar-wing", root,
                "frame.station.starbase-01.solar-wing-starboard"),
            new AssemblyModule("station.starbase-01.navigation-lights", "Navigation light system", "navigation-light-system", root,
                "frame.station.starbase-01.navigation-lights"),
            new AssemblyModule("ship.shuttle-07", "Shuttle 07", "spacecraft", "station.hangar-bay-01",
                "frame.ship.shuttle-07"),
            new AssemblyModule("ship.shuttle-07.cabin", "Shuttle 07 cabin", "spacecraft-interior", "ship.shuttle-07",
                "frame.ship.shuttle-07.cabin")
        };

        return AssemblyDesign.Create(
            "Starbase 01 — candidate engineering seed",
            AssemblyDesignKind.OrbitalStation,
            root,
            modules,
            sources:
            [
                new AssemblySourceReference(
                    SourceRepository, SourcePath, SourceCommit, AssemblyEvidence.Imported)
            ]);
    }
}
