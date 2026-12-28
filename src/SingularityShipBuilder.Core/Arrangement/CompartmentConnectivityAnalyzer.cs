namespace SingularityShipBuilder.Core.Arrangement;

/// <summary>
/// Reports graph reachability through authored openings. This is a topology aid only:
/// it does not assess route width, slope, obstructions, door operation, travel distance,
/// emergency escape adequacy or regulatory compliance.
/// </summary>
public sealed record CompartmentConnectivityAnalysis(
    bool IsArrangementValid,
    IReadOnlySet<string> TopologicallyConnectedToExterior,
    IReadOnlyList<string> NotConnectedToExterior,
    IReadOnlyList<InteriorArrangementIssue> ValidationIssues);

/// <summary>
/// Treats compartments as vertices and authored openings as undirected connections.
/// An opening with exactly one compartment endpoint connects that compartment to the exterior.
/// </summary>
public static class CompartmentConnectivityAnalyzer
{
    public static CompartmentConnectivityAnalysis Analyze(InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var validation = InteriorArrangementValidator.Validate(arrangement);
        var ids = arrangement.Compartments
            .Where(compartment => !string.IsNullOrWhiteSpace(compartment.Id))
            .Select(compartment => compartment.Id)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var known = ids.ToHashSet(StringComparer.Ordinal);
        var adjacency = ids.ToDictionary(
            id => id,
            _ => new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);
        var exteriorSeeds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var opening in arrangement.Openings)
        {
            var from = opening.FromCompartmentId;
            var to = opening.ToCompartmentId;
            if (from is null && to is not null && known.Contains(to))
                exteriorSeeds.Add(to);
            else if (to is null && from is not null && known.Contains(from))
                exteriorSeeds.Add(from);
            else if (from is not null && to is not null &&
                     known.Contains(from) && known.Contains(to) && from != to)
            {
                adjacency[from].Add(to);
                adjacency[to].Add(from);
            }
        }

        var connected = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>(exteriorSeeds);
        while (pending.TryDequeue(out var current))
        {
            if (!connected.Add(current))
                continue;
            foreach (var neighbor in adjacency[current])
                if (!connected.Contains(neighbor))
                    pending.Enqueue(neighbor);
        }

        return new CompartmentConnectivityAnalysis(
            validation.IsValid,
            connected,
            ids.Where(id => !connected.Contains(id)).Order(StringComparer.Ordinal).ToArray(),
            validation.Issues);
    }
}
