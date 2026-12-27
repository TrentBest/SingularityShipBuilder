using System.Globalization;
using TheSingularityWorkshop.Workshop.Gui;

namespace SingularityShipBuilder.Core.Arrangement;

/// <summary>
/// Projects an authored interior arrangement into the Workshop's platform-neutral GUI semantic tree.
/// The result is an inspection projection, not an editor and not an authority to mutate domain state.
/// </summary>
public static class InteriorArrangementGuiProjection
{
    /// <summary>Builds a stable-ID semantic tree for deck and compartment inspection.</summary>
    public static GuiNode Build(InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);

        var root = GuiBuilders.Column($"arrangement-{arrangement.VesselDesignId:N}-{arrangement.Revision}")
            .Child(GuiBuilders.Text("arrangement-title", "Vessel interior arrangement"))
            .Child(GuiBuilders.Text("arrangement-revision",
                $"Design revision {arrangement.VesselDesignRevision} · Arrangement revision {arrangement.Revision}"));

        var validation = InteriorArrangementValidator.Validate(arrangement);
        root.Child(GuiBuilders.Text("arrangement-validation",
            validation.IsValid
                ? "Authored arrangement inputs pass current validation."
                : $"{validation.Issues.Count} arrangement validation issue(s) require attention."));

        var connectivity = CompartmentConnectivityAnalyzer.Analyze(arrangement);
        root.Child(GuiBuilders.Text("arrangement-connectivity",
            $"{connectivity.TopologicallyConnectedToExterior.Count} compartment(s) are topologically connected to an exterior opening; {connectivity.NotConnectedToExterior.Count} are not connected through modeled openings."));
        for (var index = 0; index < connectivity.NotConnectedToExterior.Count; index++)
        {
            var compartmentId = connectivity.NotConnectedToExterior[index];
            root.Child(GuiBuilders.Text($"connectivity-unlinked-{index}",
                $"Compartment '{compartmentId}' has no modeled opening path to the exterior."));
        }

        foreach (var deck in arrangement.Decks)
        {
            var deckNode = GuiBuilders.Panel($"deck-{deck.Id}")
                .Child(GuiBuilders.Text($"deck-name-{deck.Id}", deck.Name))
                .Child(GuiBuilders.Text($"deck-elevation-{deck.Id}",
                    $"Elevation: {deck.ElevationMeters.ToString(CultureInfo.InvariantCulture)} m"));

            foreach (var compartment in arrangement.Compartments.Where(item => item.DeckId == deck.Id))
            {
                var boundary = string.Join("; ", compartment.FloorBoundary.Select(point =>
                    $"({point.X.ToString(CultureInfo.InvariantCulture)}, {point.Y.ToString(CultureInfo.InvariantCulture)})"));
                var compartmentNode = GuiBuilders.Panel($"compartment-{compartment.Id}")
                    .Child(GuiBuilders.Text($"compartment-name-{compartment.Id}", compartment.Name))
                    .Child(GuiBuilders.Text($"compartment-purpose-{compartment.Id}",
                        $"Purpose: {compartment.Purpose}"))
                    .Child(GuiBuilders.Text($"compartment-height-{compartment.Id}",
                        $"Clear height: {compartment.ClearHeightMeters.ToString(CultureInfo.InvariantCulture)} m"))
                    .Child(GuiBuilders.Text($"compartment-boundary-{compartment.Id}",
                        $"Floor boundary ({compartment.FloorBoundary.Count} points): {boundary}"));

                foreach (var station in arrangement.Stations.Where(item => item.CompartmentId == compartment.Id))
                    compartmentNode.Child(GuiBuilders.Text($"crew-station-{station.Id}",
                        $"{station.Name} · {station.Role} · interaction radius {station.InteractionRadiusMeters.ToString(CultureInfo.InvariantCulture)} m"));

                deckNode.Child(compartmentNode);
            }

            root.Child(deckNode);
        }

        foreach (var opening in arrangement.Openings)
        {
            root.Child(GuiBuilders.Text($"opening-{opening.Id}",
                $"{opening.Name} · {opening.Kind} · {opening.ClearWidthMeters.ToString(CultureInfo.InvariantCulture)} × {opening.ClearHeightMeters.ToString(CultureInfo.InvariantCulture)} m · {opening.FromCompartmentId ?? "exterior"} ↔ {opening.ToCompartmentId ?? "exterior"}"));
        }

        for (var index = 0; index < validation.Issues.Count; index++)
        {
            var issue = validation.Issues[index];
            root.Child(GuiBuilders.Warning($"validation-{index}",
                $"{issue.Code}: {issue.Message}"));
        }

        return root.Build();
    }
}
