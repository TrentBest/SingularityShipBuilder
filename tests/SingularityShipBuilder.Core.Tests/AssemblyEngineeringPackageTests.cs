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
        Guid? ownerId = null,
        int? ownerRevision = null) =>
        new(discipline, recordId, revision, "TrentBest/SingularityShipBuilder",
            "engineering/records.json",
            "0123456789abcdef0123456789abcdef01234567",
            ownerId, ownerRevision);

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
}
