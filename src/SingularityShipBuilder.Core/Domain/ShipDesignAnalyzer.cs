namespace SingularityShipBuilder.Core.Domain;

public sealed record DesignIssue(string Code, string Message, string? SlotId = null);

public sealed record ShipDesignAnalysis(
    decimal DryMassKilograms,
    decimal PowerDemandKilowatts,
    decimal PowerGenerationKilowatts,
    decimal NetPowerKilowatts,
    decimal TotalThrustKilonewtons,
    IReadOnlySet<ShipCapability> Capabilities,
    IReadOnlyList<DesignIssue> Issues)
{
    public bool IsStructurallyValid => Issues.Count == 0;
}

/// <summary>Derives vessel properties from installed component specifications.</summary>
public static class ShipDesignAnalyzer
{
    public static ShipDesignAnalysis Analyze(
        ShipDesign design,
        IEnumerable<ComponentSlot>? declaredSlots = null)
    {
        ArgumentNullException.ThrowIfNull(design);
        var issues = new List<DesignIssue>();
        var slots = (declaredSlots ?? []).ToDictionary(s => s.Id, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        decimal mass = 0, demand = 0, generation = 0, thrust = 0;
        var capabilities = new HashSet<ShipCapability>();

        foreach (var installed in design.Components)
        {
            if (string.IsNullOrWhiteSpace(installed.SlotId))
                issues.Add(new("slot.empty", "An installed component must identify its slot."));
            else if (!seen.Add(installed.SlotId))
                issues.Add(new("slot.duplicate", $"Slot '{installed.SlotId}' is occupied more than once.", installed.SlotId));

            if (installed.Quantity <= 0)
                issues.Add(new("quantity.invalid", $"Component '{installed.Definition.Name}' must have a positive quantity.", installed.SlotId));

            var component = installed.Definition;
            if (component.MassKilograms < 0 || component.PowerDemandKilowatts < 0 ||
                component.PowerGenerationKilowatts < 0 || component.ThrustKilonewtons < 0 ||
                component.ManufacturingHours < 0)
                issues.Add(new("spec.negative", $"Component '{component.Name}' contains a negative engineering value.", installed.SlotId));

            if (slots.TryGetValue(installed.SlotId, out var slot) &&
                component.CompatibleSlotTypes is { Count: > 0 } compatible &&
                !compatible.Contains(slot.SlotType))
                issues.Add(new("slot.incompatible",
                    $"Component '{component.Name}' is not compatible with slot type '{slot.SlotType}'.", installed.SlotId));

            mass += component.MassKilograms * installed.Quantity;
            demand += component.PowerDemandKilowatts * installed.Quantity;
            generation += component.PowerGenerationKilowatts * installed.Quantity;
            thrust += component.ThrustKilonewtons * installed.Quantity;
            if (component.Provides is not null)
                capabilities.UnionWith(component.Provides);
        }

        foreach (var required in slots.Values.Where(s => s.Required && !seen.Contains(s.Id)))
            issues.Add(new("slot.required", $"Required slot '{required.Id}' is unoccupied.", required.Id));

        return new ShipDesignAnalysis(mass, demand, generation, generation - demand,
            thrust, capabilities, issues);
    }
}
