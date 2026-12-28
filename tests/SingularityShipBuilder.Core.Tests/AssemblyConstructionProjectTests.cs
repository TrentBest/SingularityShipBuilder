using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyConstructionProjectTests
{
    private static (AssemblyDesign Assembly, AssemblyEngineeringPackage Package) Fixture()
    {
        var assembly = AssemblyDesign.Create(
            "Starbase candidate",
            AssemblyDesignKind.OrbitalStation,
            "station",
            [new AssemblyModule("station", "Station", "orbital-installation", null, "station.root")]);
        var package = AssemblyEngineeringPackage.Create(
            "Starbase engineering package",
            assembly,
            [AssemblyDisciplineKind.Structure]);
        return (assembly, package);
    }

    [Fact]
    public void ProjectMovesThroughExplicitEvidenceBackedLifecycle()
    {
        var (assembly, package) = Fixture();
        var proposed = AssemblyConstructionProject.Propose("Starbase 01 build", assembly, package);
        var planned = proposed.Plan("facility.orbital-yard-01", Guid.NewGuid(), 1);
        var underway = planned.BeginConstruction("authorization:work-order-01");
        var commissioned = underway.Commission(
            "completion:inspection-record-01",
            "acceptance:commissioning-board-01");

        Assert.Equal(AssemblyConstructionProjectStatus.Proposed, proposed.Status);
        Assert.Equal(AssemblyConstructionProjectStatus.Planned, planned.Status);
        Assert.Equal(AssemblyConstructionProjectStatus.UnderConstruction, underway.Status);
        Assert.Equal(AssemblyConstructionProjectStatus.Commissioned, commissioned.Status);
        Assert.Equal(4, commissioned.Revision);
        Assert.True(AssemblyConstructionProjectValidator.Validate(
            commissioned, assembly, package).IsValid);
    }

    [Fact]
    public void CannotBeginConstructionBeforePlanning()
    {
        var (assembly, package) = Fixture();
        var proposed = AssemblyConstructionProject.Propose("Candidate build", assembly, package);

        Assert.Throws<InvalidOperationException>(() =>
            proposed.BeginConstruction("authorization:missing-plan"));
    }

    [Fact]
    public void CannotCommissionBeforeConstructionHasStarted()
    {
        var (assembly, package) = Fixture();
        var planned = AssemblyConstructionProject.Propose("Candidate build", assembly, package)
            .Plan("facility-01", Guid.NewGuid(), 1);

        Assert.Throws<InvalidOperationException>(() =>
            planned.Commission("completion-01", "acceptance-01"));
    }

    [Fact]
    public void RejectsProjectWithStaleAssemblyOrPackageRevision()
    {
        var (assembly, package) = Fixture();
        var project = AssemblyConstructionProject.Propose("Candidate build", assembly, package);
        var revisedAssembly = assembly.Revise(assembly.Modules, assembly.Interfaces,
            assembly.Attachments, assembly.Sources);

        var result = AssemblyConstructionProjectValidator.Validate(
            project, revisedAssembly, package);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.project.revision.pin.mismatch");
    }

    [Fact]
    public void RejectsCommissionedProjectWithoutCompletionAndAcceptanceEvidence()
    {
        var (assembly, package) = Fixture();
        var project = AssemblyConstructionProject.Propose("Candidate build", assembly, package)
            with
            {
                Status = AssemblyConstructionProjectStatus.Commissioned,
                FacilityId = "facility-01",
                ConstructionPlanId = Guid.NewGuid(),
                ConstructionPlanRevision = 1,
                AuthorizationEvidenceReference = "authorization-01"
            };

        var result = AssemblyConstructionProjectValidator.Validate(project, assembly, package);

        Assert.Contains(result.Issues, issue =>
            issue.Code == "assembly.project.commissioning.evidence.missing");
    }

    [Fact]
    public void PlanTransitionRequiresFacilityAndPlanRevision()
    {
        var (assembly, package) = Fixture();
        var proposed = AssemblyConstructionProject.Propose("Candidate build", assembly, package);

        Assert.Throws<ArgumentException>(() =>
            proposed.Plan("facility-01", Guid.Empty, 1));
        Assert.Throws<ArgumentException>(() =>
            proposed.Plan("facility-01", Guid.NewGuid(), 0));
    }
}
