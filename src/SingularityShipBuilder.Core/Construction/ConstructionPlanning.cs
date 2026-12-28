namespace SingularityShipBuilder.Core.Construction;

using SingularityShipBuilder.Core.Domain;

public sealed record Shipyard(
    Guid Id,
    string Name,
    IReadOnlySet<string> ManufacturingProcesses,
    IReadOnlyDictionary<string, decimal> Inventory,
    decimal AvailableWorkHoursPerSimulationHour);

public sealed record ConstructionPlan(
    Guid ShipyardId,
    Guid DesignId,
    int DesignRevision,
    IReadOnlyDictionary<string, decimal> RequiredResources,
    decimal TotalWorkHours,
    decimal EstimatedSimulationHours,
    IReadOnlyList<string> Blockers)
{
    public bool IsBuildable => Blockers.Count == 0;
}

/// <summary>Evaluates a design against one facility without mutating inventory.</summary>
public static class ConstructionPlanner
{
    public static ConstructionPlan Plan(ShipDesign design, Shipyard shipyard)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(shipyard);
        var blockers = new List<string>();
        var analysis = ShipDesignAnalyzer.Analyze(design);
        blockers.AddRange(analysis.Issues.Select(i => $"{i.Code}: {i.Message}"));

        var resources = new Dictionary<string, decimal>(StringComparer.Ordinal);
        decimal work = 0;
        foreach (var installed in design.Components)
        {
            var definition = installed.Definition;
            work += definition.ManufacturingHours * installed.Quantity;

            var requiredProcesses = definition.RequiredManufacturingProcesses
                ?? new HashSet<string>(StringComparer.Ordinal);
            foreach (var process in requiredProcesses)
                if (!shipyard.ManufacturingProcesses.Contains(process))
                    blockers.Add($"Shipyard lacks required manufacturing process '{process}' for {definition.Name}.");

            if (definition.ResourceCost is null) continue;
            foreach (var (resource, amount) in definition.ResourceCost)
                resources[resource] = resources.GetValueOrDefault(resource) + amount * installed.Quantity;
        }

        foreach (var (resource, amount) in resources)
        {
            var available = shipyard.Inventory.GetValueOrDefault(resource);
            if (available < amount)
                blockers.Add($"Insufficient {resource}: requires {amount}, available {available}.");
        }

        if (shipyard.AvailableWorkHoursPerSimulationHour <= 0)
            blockers.Add("Shipyard work capacity must be greater than zero.");

        var estimated = shipyard.AvailableWorkHoursPerSimulationHour > 0
            ? work / shipyard.AvailableWorkHoursPerSimulationHour
            : 0;

        return new ConstructionPlan(shipyard.Id, design.Id, design.Revision,
            resources, work, estimated, blockers);
    }
}
