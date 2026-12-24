using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class Starbase01CandidateSeedTests
{
    [Fact]
    public void SeedPreservesCandidateModuleHierarchyAndImmutableSourcePin()
    {
        var seed = Starbase01CandidateSeed.Create();

        Assert.Equal(15, seed.Modules.Count);
        Assert.Equal("station.starbase-01", seed.RootModuleId);
        Assert.All(seed.Modules, module => Assert.Equal(AssemblyModuleStatus.Candidate, module.Status));
        Assert.Contains(seed.Modules, module =>
            module.Id == "ship.shuttle-07" && module.ParentModuleId == "station.hangar-bay-01");
        Assert.Contains(seed.Modules, module =>
            module.Id == "ship.shuttle-07.cabin" && module.ParentModuleId == "ship.shuttle-07");
        Assert.Equal(Starbase01CandidateSeed.SourceCommit, Assert.Single(seed.Sources).CommitSha);
        Assert.Empty(seed.Interfaces);
        Assert.Empty(seed.Attachments);
        Assert.True(AssemblyDesignValidator.Validate(seed).IsValid);
    }

    [Fact]
    public void SeedReadinessExposesUnknownEngineeringInterfacesAndAttachments()
    {
        var seed = Starbase01CandidateSeed.Create();

        var readiness = AssemblyDesignReadinessEvaluator.Evaluate(seed);

        Assert.Equal(15, readiness.ModulesWithoutInterfaces.Count);
        Assert.Equal(14, readiness.ModulesWithoutParentAttachments.Count);
        Assert.Equal(14, readiness.ModulesWithoutPlacements.Count);
        Assert.Empty(readiness.UnpinnedImportedSources);
        Assert.True(readiness.HasUnresolvedDesignInputs);
    }
}
