using SingularityShipBuilder.Core.Assembly;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AssemblyDesignTests
{
    private static AssemblyDesign ValidDesign() =>
        AssemblyDesign.Create(
            "Test station",
            AssemblyDesignKind.OrbitalStation,
            "station",
            [
                new("station", "Station", "orbital-installation", null, "station.root",
                    AssemblyModuleStatus.Defined),
                new("ring", "Habitat ring", "habitat-ring", "station", "ring.local",
                    AssemblyModuleStatus.Defined)
            ],
            [
                new("station.ring.interface", "station", "module-mount", "structural-mount", "station.root"),
                new("ring.station.interface", "ring", "root-mount", "structural-mount", "ring.local")
            ],
            [
                new("attachment.ring", "station.ring.interface", "ring.station.interface",
                    AssemblyAttachmentKind.Rigid, AssemblyEvidence.UserSpecified)
            ]);

    [Fact]
    public void ValidatesARevisionedAssemblyWithExplicitModuleAttachment()
    {
        var result = AssemblyDesignValidator.Validate(ValidDesign());

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void RejectsUnresolvedModuleParent()
    {
        var design = ValidDesign() with
        {
            Modules =
            [
                new("station", "Station", "orbital-installation", null, "station.root"),
                new("ring", "Ring", "habitat-ring", "missing-parent", "ring.local")
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.module.parent.unresolved");
    }

    [Fact]
    public void RejectsModuleHierarchyCycles()
    {
        var design = ValidDesign() with
        {
            Modules =
            [
                new("station", "Station", "orbital-installation", null, "station.root"),
                new("ring", "Ring", "habitat-ring", "spoke", "ring.local"),
                new("spoke", "Spoke", "habitat-spoke", "ring", "spoke.local")
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.module.hierarchy.cycle");
    }

    [Fact]
    public void RejectsAttachmentBetweenNonParentAndChildModules()
    {
        var design = ValidDesign() with
        {
            Modules = ValidDesign().Modules.Concat(
                [new AssemblyModule("dock", "Dock", "docking-berth", "ring", "dock.local")]).ToArray(),
            Interfaces = ValidDesign().Interfaces.Concat(
                [new AssemblyInterface("dock.interface", "dock", "root-mount", "structural-mount", "dock.local")]).ToArray(),
            Attachments =
            [
                new("attachment.invalid", "station.ring.interface", "dock.interface",
                    AssemblyAttachmentKind.Rigid, AssemblyEvidence.UserSpecified)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.attachment.hierarchy.mismatch");
    }

    [Fact]
    public void ReadinessReportsMissingInterfacesAndAttachmentsWithoutInventingThem()
    {
        var design = AssemblyDesign.Create(
            "Candidate station",
            AssemblyDesignKind.OrbitalStation,
            "station",
            [
                new("station", "Station", "orbital-installation", null, "station.root"),
                new("ring", "Ring", "habitat-ring", "station", "ring.local")
            ],
            sources:
            [
                new("TrentBest/raWWar", "data/starbase-01.json", null, AssemblyEvidence.Imported)
            ]);

        var report = AssemblyDesignReadinessEvaluator.Evaluate(design);

        Assert.Contains("ring", report.ModulesWithoutInterfaces);
        Assert.Contains("ring", report.ModulesWithoutParentAttachments);
        Assert.Contains("ring", report.CandidateModules);
        Assert.Contains("TrentBest/raWWar/data/starbase-01.json", report.UnpinnedImportedSources);
        Assert.True(report.HasUnresolvedDesignInputs);
    }

    [Fact]
    public void ReadinessReportsMissingModulePlacementsSeparatelyFromAttachments()
    {
        var design = ValidDesign() with { Attachments = [] };

        var report = AssemblyDesignReadinessEvaluator.Evaluate(design);

        Assert.Equal(["ring"], report.ModulesWithoutPlacements);
        Assert.Contains("ring", report.ModulesWithoutParentAttachments);
        Assert.True(report.HasUnresolvedDesignInputs);
    }

    [Fact]
    public void AuthoredPlacementClearsOnlyThePlacementReadinessGap()
    {
        var design = ValidDesign() with
        {
            Attachments = [],
            Placements =
            [
                new("ring", "station.root", 0, 12.5, -3, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]
        };

        var report = AssemblyDesignReadinessEvaluator.Evaluate(design);

        Assert.Empty(report.ModulesWithoutPlacements);
        Assert.Contains("ring", report.ModulesWithoutParentAttachments);
    }

    [Fact]
    public void RejectsImportedAttachmentsWithoutEvidenceReference()
    {
        var design = ValidDesign() with
        {
            Attachments =
            [
                new("attachment.ring", "station.ring.interface", "ring.station.interface",
                    AssemblyAttachmentKind.Rigid, AssemblyEvidence.Imported)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.attachment.provenance.missing");
    }

    [Fact]
    public void RejectsDuplicateModuleLocalFrameIdentifiers()
    {
        var design = ValidDesign() with
        {
            Modules = ValidDesign().Modules.Select(module =>
                module with { CoordinateFrameId = "shared.frame" }).ToArray()
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.module.frame.duplicate");
    }

    [Fact]
    public void ReportsUnspecifiedAttachmentKindAsAnOpenDesignInput()
    {
        var design = ValidDesign() with
        {
            Attachments =
            [
                new("attachment.ring", "station.ring.interface", "ring.station.interface",
                    AssemblyAttachmentKind.Unspecified, AssemblyEvidence.UserSpecified)
            ]
        };

        var report = AssemblyDesignReadinessEvaluator.Evaluate(design);

        Assert.Contains("attachment.ring", report.AttachmentsWithoutDefinedConnection);
        Assert.True(report.HasUnresolvedDesignInputs);
    }

    [Fact]
    public void RejectsNonImmutableImportedSourceRevision()
    {
        var design = ValidDesign() with
        {
            Sources =
            [
                new("TrentBest/raWWar", "data/starbase-01.json", "development", AssemblyEvidence.Imported)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.source.commit.invalid");
        Assert.Contains("TrentBest/raWWar/data/starbase-01.json",
            AssemblyDesignReadinessEvaluator.Evaluate(design).UnpinnedImportedSources);
    }

    [Fact]
    public void AcceptsAnExplicitFiniteNormalizedModulePlacement()
    {
        var design = ValidDesign() with
        {
            Placements =
            [
                new("ring", "station.root", 0, 12.5, -3, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.DoesNotContain(result.Issues, issue => issue.Code.StartsWith("assembly.placement.", StringComparison.Ordinal));
    }

    [Fact]
    public void RejectsPlacementWithUnresolvedParentFrame()
    {
        var design = ValidDesign() with
        {
            Placements =
            [
                new("ring", "unknown.frame", 0, 0, 0, 0, 0, 0, 1,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.placement.parent-frame.unresolved");
    }

    [Fact]
    public void RejectsNonFiniteTranslationAndNonNormalizedOrientation()
    {
        var design = ValidDesign() with
        {
            Placements =
            [
                new("ring", "station.root", double.NaN, 0, 0, 0, 0, 0, 2,
                    AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified)
            ]
        };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.placement.translation.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.placement.orientation.invalid");
    }

    [Fact]
    public void RejectsDuplicateAndRootModulePlacements()
    {
        var placement = new AssemblyPlacement("station", "station.root", 0, 0, 0, 0, 0, 0, 1,
            AssemblyLengthUnit.Metre, AssemblyEvidence.UserSpecified);
        var design = ValidDesign() with { Placements = [placement, placement] };

        var result = AssemblyDesignValidator.Validate(design);

        Assert.Contains(result.Issues, issue => issue.Code == "assembly.placement.module.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "assembly.placement.root.invalid");
    }
}
