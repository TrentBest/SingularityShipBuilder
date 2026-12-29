using TheSingularityWorkshop.Physics.Energy;
using TheSingularityWorkshop.Physics.Thermodynamics;
using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Authored, fixed-temperature radiator surface facing an ideal deep-space blackbody boundary.
/// This is a declared boundary calculation, not a panel thermal-state or attitude model.
/// </summary>
public sealed record VesselThermalRadiatorProfile(
    string Id,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    double SurfaceTemperatureKelvin,
    double SpaceTemperatureKelvin,
    double SurfaceEmissivityFraction,
    double ExchangeAreaSquareMeters)
{
    /// <summary>Installed ShipDesign component slot occupied by this radiator assembly.</summary>
    public string? InstalledComponentSlotId { get; init; }
}

public sealed record VesselThermalRadiatorIssue(string Code, string Message);

/// <summary>One host-tick comparison of generator rejected heat and ideal radiator capacity.</summary>
public sealed record VesselThermalRadiatorObservation(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string RadiatorId,
    long LogicalTick,
    double TimeStepSeconds,
    double GeneratorRejectedHeatWatts,
    double NetRadiativePowerWatts,
    double AvailableHeatRejectionWatts,
    double NetRadiativeHeatGainWatts,
    double UnrejectedHeatWatts,
    bool IsHeatRejectionSufficient,
    ThermalRadiationExchangeSample PhysicsExchange,
    string PhysicsSourceRevision);

public sealed record VesselThermalRadiatorResult(
    VesselThermalRadiatorObservation? Observation,
    IReadOnlyList<VesselThermalRadiatorIssue> Issues)
{
    public bool IsSuccess => Observation is not null && Issues.Count == 0;
}

/// <summary>
/// Compares the Physics thermal-conversion rejected-heat ledger with a declared ideal radiator
/// surface using Physics' parallel-gray-surface radiation calculation.
/// </summary>
/// <remarks>
/// The radiator is held at the caller-authored surface temperature for this observation.
/// The second surface is an ideal blackbody space reference with emissivity 1 and view factor 1,
/// exactly matching the Physics provider's parallel-surface assumptions. No radiator mass,
/// deployment, orientation, occlusion, finite view factor, panel temperature evolution,
/// coolant flow, pump power, or thermal storage is inferred. Only the conversion provider's
/// RejectedThermalEnergyJoules are treated as radiator demand; generator shaft energy not
/// delivered electrically is not assumed to become heat.
/// The host supplies logical time; this method does not advance it.
/// </remarks>
public static class VesselThermalRadiatorRuntime
{
    /// <summary>Exact Physics source revision pinned by the ShipBuilder development build.</summary>
    public const string PhysicsSourceRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";

    public static VesselThermalRadiatorResult Observe(
        VesselThermalRadiatorProfile profile,
        ThermalPowerConversionObservation conversion,
        ShipDesign design,
        InteriorArrangement arrangement,
        long logicalTick,
        double timeStepSeconds)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(conversion);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = new List<VesselThermalRadiatorIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (string.IsNullOrWhiteSpace(profile.Id))
            Add("thermal.radiator.identity.invalid", "A stable radiator identity is required.");
        if (profile.VesselDesignId == Guid.Empty || profile.VesselDesignId != design.Id ||
            arrangement.VesselDesignId != design.Id)
            Add("thermal.radiator.design.identity.mismatch",
                "Radiator, design, and arrangement must share one vessel identity.");
        if (profile.VesselDesignRevision <= 0 || profile.VesselDesignRevision != design.Revision ||
            arrangement.VesselDesignRevision != design.Revision)
            Add("thermal.radiator.design.revision.mismatch",
                "Radiator, design, and arrangement must share one vessel-design revision.");
        if (profile.ArrangementRevision <= 0 || profile.ArrangementRevision != arrangement.Revision)
            Add("thermal.radiator.arrangement.revision.mismatch",
                "The radiator must reference the exact supplied arrangement revision.");
        if (logicalTick < 0)
            Add("thermal.radiator.tick.invalid", "The host logical tick must be non-negative.");
        if (!double.IsFinite(timeStepSeconds) || timeStepSeconds <= 0d)
            Add("thermal.radiator.time_step.invalid", "The host interval must be positive and finite.");
        if (!double.IsFinite(profile.SurfaceTemperatureKelvin) || profile.SurfaceTemperatureKelvin < 0d)
            Add("thermal.radiator.surface_temperature.invalid", "Radiator surface temperature must be finite and non-negative.");
        if (!double.IsFinite(profile.SpaceTemperatureKelvin) || profile.SpaceTemperatureKelvin < 0d)
            Add("thermal.radiator.space_temperature.invalid", "Space reference temperature must be finite and non-negative.");
        if (!double.IsFinite(profile.SurfaceEmissivityFraction) ||
            profile.SurfaceEmissivityFraction < 0d || profile.SurfaceEmissivityFraction > 1d)
            Add("thermal.radiator.emissivity.invalid", "Radiator emissivity must be finite and within [0, 1].");
        if (!double.IsFinite(profile.ExchangeAreaSquareMeters) || profile.ExchangeAreaSquareMeters <= 0d)
            Add("thermal.radiator.area.invalid", "Radiator exchange area must be positive and finite.");
        if (!double.IsFinite(conversion.RejectedThermalEnergyJoules) ||
            conversion.RejectedThermalEnergyJoules < 0d)
            Add("thermal.radiator.rejected_heat.invalid",
                "The Physics conversion must provide finite non-negative rejected thermal energy.");

        if (issues.Count > 0)
            return Failure(issues);

        ThermalRadiationExchangeSample exchange;
        try
        {
            exchange = ThermalRadiation.CalculateParallelSurfaceExchange(
                profile.Id,
                $"deep-space-reference:{profile.Id}",
                profile.SurfaceTemperatureKelvin,
                profile.SpaceTemperatureKelvin,
                profile.SurfaceEmissivityFraction,
                1d,
                profile.ExchangeAreaSquareMeters);
        }
        catch (Exception exception) when (exception is ArgumentException or ArithmeticException)
        {
            return Failure("thermal.radiator.physics_exchange.failed",
                $"The pinned Physics radiation calculation rejected the profile: {exception.Message}");
        }

        var rejectedHeatWatts = conversion.RejectedThermalEnergyJoules / timeStepSeconds;
        if (!double.IsFinite(rejectedHeatWatts) || rejectedHeatWatts < 0d ||
            !double.IsFinite(exchange.NetPowerFromFirstToSecondWatts))
            return Failure("thermal.radiator.observation.non_finite",
                "The thermal rejection observation exceeded the finite numeric range.");

        var availableRejectionWatts = Math.Max(0d, exchange.NetPowerFromFirstToSecondWatts);
        var netHeatGainWatts = Math.Max(0d, -exchange.NetPowerFromFirstToSecondWatts);
        var unrejectedHeatWatts = Math.Max(0d, rejectedHeatWatts - availableRejectionWatts);

        return new(new VesselThermalRadiatorObservation(
            profile.VesselDesignId,
            profile.VesselDesignRevision,
            profile.ArrangementRevision,
            profile.Id,
            logicalTick,
            timeStepSeconds,
            rejectedHeatWatts,
            exchange.NetPowerFromFirstToSecondWatts,
            availableRejectionWatts,
            netHeatGainWatts,
            unrejectedHeatWatts,
            unrejectedHeatWatts == 0d,
            exchange,
            PhysicsSourceRevision), Array.Empty<VesselThermalRadiatorIssue>());
    }

    private static VesselThermalRadiatorResult Failure(IEnumerable<VesselThermalRadiatorIssue> issues) =>
        new(null, issues.ToArray());

    private static VesselThermalRadiatorResult Failure(string code, string message) =>
        new(null, [new VesselThermalRadiatorIssue(code, message)]);
}
