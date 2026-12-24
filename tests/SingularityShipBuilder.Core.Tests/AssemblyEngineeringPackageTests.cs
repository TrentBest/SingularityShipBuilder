using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyEngineeringPackageTests
{
    private static AssemblyDesign Assembly() =>
        AssemblyDesign.Create(
            "Orbital station",
            AssemblyDesignKind.OrbitalStation,
            "station",
            [new AssemblyModule("station", "Station", "orbital-installation", null, "station.root")]);

    private static AssemblyDisciplineRevisionPin Pin(
        AssemblyDisciplineKind discipline,
        string recordId = "record-01",
        int revision = 1,
        string? moduleId = null,
        Guid? ownerId = null,
        int? ownerRevision = null) =>
        new(discipline, recordId, revision, "TrentBest/SingularityShipBuilder",
            "engineering/records.json",
            "0123456789abcdef0123456789abcdef01234567",
            moduleId, ownerId, ownerRevision);

    [Fact]
    public void ValidatesPackageWhenAssemblyAndDisciplinePinsAreExact()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station engineering package",
            assembly,
            [AssemblyDisciplineKind.Structure, AssemblyDisciplineKind.Propulsion],
            [
                Pin(AssemblyDisciplineKind.Structure, "structure-01"),
                Pin(AssemblyDisciplineKind.Propulsion, "propulsion-01")
            ]);

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
        Assert.Empty(AssemblyEngineeringPackageReadinessEvaluator.Evaluate(package).MissingRequiredDisciplines);
    }

    [Fact]
    public void RejectsPackagePinnedToDifferentAssemblyRevision()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station package", assembly, [AssemblyDisciplineKind.Structure]) with
        {
            AssemblyDesignRevision = assembly.Revision + 1
        };

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.package.assembly.pin.mismatch");
    }

    [Fact]
    public void ReadinessReportsRequiredDisciplinesThatHaveNoRevisionPin()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station package",
            assembly,
            [
                AssemblyDisciplineKind.Hull,
                AssemblyDisciplineKind.Structure,
                AssemblyDisciplineKind.Propulsion
            ],
            [Pin(AssemblyDisciplineKind.Structure)]);

        var readiness = AssemblyEngineeringPackageReadinessEvaluator.Evaluate(package);

        Assert.Equal(
            new[] { AssemblyDisciplineKind.Hull, AssemblyDisciplineKind.Propulsion },
            readiness.MissingRequiredDisciplines);
        Assert.True(readiness.HasUnresolvedDisciplines);
    }

    [Fact]
    public void RejectsDisciplinePinsWithInconsistentOwnerDesignRevisions()
    {
        var assembly = Assembly();
        var firstDesignId = Guid.NewGuid();
        var secondDesignId = Guid.NewGuid();
        var package = AssemblyEngineeringPackage.Create(
            "Vessel package",
            assembly,
            [AssemblyDisciplineKind.InteriorArrangement, AssemblyDisciplineKind.Structure],
            [
                Pin(AssemblyDisciplineKind.InteriorArrangement, "interior-01", ownerId: firstDesignId, ownerRevision: 2),
                Pin(AssemblyDisciplineKind.Structure, "structure-01", ownerId: secondDesignId, ownerRevision: 2)
            ]);

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.package.pin.owner.mismatch");
    }

    [Fact]
    public void RejectsDuplicateDisciplinePinsAndMalformedSourceCommit()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station package",
            assembly,
            [AssemblyDisciplineKind.Structure],
            [
                Pin(AssemblyDisciplineKind.Structure, "structure-a"),
                Pin(AssemblyDisciplineKind.Structure, "structure-b") with { SourceCommitSha = "development" }
            ]);

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.package.pin.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.package.pin.invalid");
    }

    [Fact]
    public void AllowsSameDisciplineForDifferentModulesWithIndependentOwnerDesigns()
    {
        var root = Assembly();
        var assembly = root.Revise(
            [
                new AssemblyModule("station", "Station", "orbital-installation", null, "station.root"),
                new AssemblyModule("shuttle-a", "Shuttle A", "spacecraft", "station", "shuttle-a.local"),
                new AssemblyModule("shuttle-b", "Shuttle B", "spacecraft", "station", "shuttle-b.local")
            ],
            root.Interfaces, root.Attachments, root.Sources);
        var package = AssemblyEngineeringPackage.Create(
            "Station fleet package",
            assembly,
            [AssemblyDisciplineKind.ShipDesign],
            [
                Pin(AssemblyDisciplineKind.ShipDesign, "design-a", moduleId: "shuttle-a",
                    ownerId: Guid.NewGuid(), ownerRevision: 1),
                Pin(AssemblyDisciplineKind.ShipDesign, "design-b", moduleId: "shuttle-b",
                    ownerId: Guid.NewGuid(), ownerRevision: 4)
            ]);

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RejectsDisciplinePinForUnknownAssemblyModule()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station package",
            assembly,
            [AssemblyDisciplineKind.Structure],
            [Pin(AssemblyDisciplineKind.Structure, moduleId: "missing-module")]);

        var result = AssemblyEngineeringPackageValidator.Validate(package, assembly);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.package.pin.invalid");
    }

    [Fact]
    public void PackageRevisionAdvancesAndPinsNewAssemblyRevision()
    {
        var assembly = Assembly();
        var package = AssemblyEngineeringPackage.Create(
            "Station package", assembly, [AssemblyDisciplineKind.Structure]);
        var revisedAssembly = assembly.Revise(assembly.Modules, assembly.Interfaces,
            assembly.Attachments, assembly.Sources);

        var revised = package.Revise(
            revisedAssembly,
            [AssemblyDisciplineKind.Structure, AssemblyDisciplineKind.Hull],
            [Pin(AssemblyDisciplineKind.Structure)]);

        Assert.Equal(package.Revision + 1, revised.Revision);
        Assert.Equal(revisedAssembly.Revision, revised.AssemblyDesignRevision);
        Assert.Equal(revisedAssembly.Id, revised.AssemblyDesignId);
    }

    [Fact]
    public void AssemblyAwareReadinessCombinesDisciplineCoverageAndStarbaseDesignGaps()
    {
        var assembly = Starbase01CandidateSeed.Create();
        var package = AssemblyEngineeringPackage.Create(
            "Starbase 01 engineering package",
            assembly,
            [
                AssemblyDisciplineKind.Hull,
                AssemblyDisciplineKind.InteriorArrangement,
                AssemblyDisciplineKind.Structure,
                AssemblyDisciplineKind.Propulsion
            ]);

        var readiness = AssemblyEngineeringPackageReadinessEvaluator.Evaluate(package, assembly);

        Assert.Equal(
            new[]
            {
                AssemblyDisciplineKind.Hull,
                AssemblyDisciplineKind.InteriorArrangement,
                AssemblyDisciplineKind.Structure,
                AssemblyDisciplineKind.Propulsion
            },
            readiness.MissingRequiredDisciplines);
        Assert.NotNull(readiness.AssemblyDesignReadiness);
        Assert.Equal(15, readiness.AssemblyDesignReadiness.ModulesWithoutInterfaces.Count);
        Assert.Equal(14, readiness.AssemblyDesignReadiness.ModulesWithoutParentAttachments.Count);
        Assert.Equal(14, readiness.AssemblyDesignReadiness.ModulesWithoutPlacements.Count);
        Assert.Equal(15, readiness.AssemblyDesignReadiness.CandidateModules.Count);
        Assert.True(readiness.HasUnresolvedDisciplines);
        Assert.True(readiness.HasUnresolvedDesignInputs);
        Assert.True(readiness.HasUnresolvedEngineeringInputs);
    }

}
