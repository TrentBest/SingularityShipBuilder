using SingularityShipBuilder.Core.Domain;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class PropulsionModelTests
{
    [Fact]
    public void AnalysisDerivesInstalledPropulsionTotalsAndPerUnitSpecificImpulse()
    {
        var design = ShipDesign.Create("Ion courier");
        var model = PropulsionModel.Create(design.Id, design.Revision,
        [
            new("port-ion", "Port ion engine", PropulsionTechnology.Ion,
                420m, 2.4m, 85m, 0.0002m, "xenon"),
            new("starboard-ion", "Starboard ion engine", PropulsionTechnology.Ion,
                420m, 2.4m, 85m, 0.0002m, "xenon")
        ]);

        var result = PropulsionModelAnalyzer.Analyze(model, design);

        Assert.True(result.IsValid);
        Assert.Equal(840m, result.TotalInstalledMassKilograms);
        Assert.Equal(4.8m, result.TotalThrustNewtons);
        Assert.Equal(170m, result.TotalPowerDemandKilowatts);
        Assert.Equal(0.0004m, result.TotalPropellantMassFlowKilogramsPerSecond);
        Assert.True(result.Units[0].SpecificImpulseSeconds.HasValue);
        Assert.Equal(2.4m / (0.0002m * 9.80665m),
            result.Units[0].SpecificImpulseSeconds!.Value);
    }

    [Fact]
    public void AnalysisRejectsAPropulsionModelFromAnotherDesignRevision()
    {
        var design = ShipDesign.Create("Revisioned vessel");
        var model = PropulsionModel.Create(design.Id, design.Revision,
            [new("main", "Main engine", PropulsionTechnology.ChemicalRocket,
                100m, 10_000m, 0m, 0.5m, "lox-rp1")]);
        var revisedDesign = design.Revise([]);

        var result = PropulsionModelAnalyzer.Analyze(model, revisedDesign);

        Assert.Contains(result.Issues,
            issue => issue.Code == "propulsion.design.revision.mismatch");
    }

    [Fact]
    public void AnalysisRequiresPropellantIdentityWhenMassFlowIsDeclared()
    {
        var design = ShipDesign.Create("Test vessel");
        var model = PropulsionModel.Create(design.Id, design.Revision,
            [new("ion", "Ion engine", PropulsionTechnology.Ion,
                10m, 1m, 5m, 0.001m)]);

        var result = PropulsionModelAnalyzer.Analyze(model, design);

        Assert.Contains(result.Issues,
            issue => issue.Code == "propulsion.propellant.reference.missing");
    }

    [Fact]
    public void AnalysisAllowsZeroPropellantFlowForSailAndElectricPropellerInputs()
    {
        var design = ShipDesign.Create("Wind-assisted vessel");
        var model = PropulsionModel.Create(design.Id, design.Revision,
        [
            new("sail", "Wing sail", PropulsionTechnology.Sail, 500m, 0m, 0m, 0m),
            new("prop", "Electric propeller", PropulsionTechnology.ElectricPropeller,
                80m, 1_200m, 45m, 0m)
        ]);

        var result = PropulsionModelAnalyzer.Analyze(model, design);

        Assert.True(result.IsValid);
        Assert.Equal(1_200m, result.TotalThrustNewtons);
        Assert.All(result.Units, unit => Assert.Null(unit.SpecificImpulseSeconds));
    }

    [Fact]
    public void AnalysisRequiresPowerAndPropellantFlowForElectricThrusters()
    {
        var design = ShipDesign.Create("Incomplete electric propulsion");
        var model = PropulsionModel.Create(design.Id, design.Revision,
            [new("ion", "Ion engine", PropulsionTechnology.Ion,
                10m, 1m, 0m, 0m)]);

        var result = PropulsionModelAnalyzer.Analyze(model, design);

        Assert.Contains(result.Issues,
            issue => issue.Code == "propulsion.electric.power.missing");
        Assert.Contains(result.Issues,
            issue => issue.Code == "propulsion.electric.propellant.flow.missing");
    }

    [Fact]
    public void AnalysisRejectsDuplicatePropulsionUnitIdentitiesAndNegativeInputs()
    {
        var design = ShipDesign.Create("Invalid propulsion");
        var model = PropulsionModel.Create(design.Id, design.Revision,
        [
            new("main", "Main engine", PropulsionTechnology.Other,
                10m, 5m, 2m, 0m),
            new("main", "Duplicate engine", PropulsionTechnology.Other,
                -1m, 5m, 2m, 0m)
        ]);

        var result = PropulsionModelAnalyzer.Analyze(model, design);

        Assert.Contains(result.Issues, issue => issue.Code == "propulsion.unit.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "propulsion.input.negative");
    }

}
