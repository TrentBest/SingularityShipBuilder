using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralAnalysisInputTests
{
    private const string MaterialReference = "physics:material:steel";
    private const string SectionId = "section:keel";
    private static readonly Guid DesignId = Guid.Parse("8a54d43c-9d62-4c5e-9b8e-cc7f7c94d1f2");

    private static (StructuralModel Model, StructuralSectionCatalogue Sections,
        StructuralMaterialEvidenceSet Materials, StructuralBoundaryConditionSet Supports,
        StructuralLoadCombinationSet Combinations, StructuralMemberEndReleaseSet Releases, StructuralCoordinateFrameSet Frames) CreateInputs()
    {
        var model = StructuralModel.Create(DesignId, 5,
            [
                new("bow", "Bow", new("vessel", 0m, 0m, 0m)),
                new("stern", "Stern", new("vessel", 8m, 0m, 0m))
            ],
            [
                new("keel", "Keel girder", StructuralMemberKind.Keel,
                    "bow", "stern", SectionId, MaterialReference)
            ],
            loadCases:
            [
                new("dead", "Dead load",
                [
                    new("bow", "vessel", 0m, 0m, -1000m, 0m, 0m, 0m,
                        StructuralLoadEvidence.UserSpecified)
                ])
            ]);
        var sections = StructuralSectionCatalogue.Create(model,
        [
            new(SectionId, "Keel section", 1, 0.004m, 0.00003m, 0.000004m, 0.0000002m,
                StructuralSectionEvidence.Imported, "catalogue:steel:section-1")
        ]);
        var materials = StructuralMaterialEvidenceSet.Create(model,
        [
            new(MaterialReference,
                new("steel", "4", "structural-steel", "2",
                    "0123456789abcdef0123456789abcdef01234567"),
                [
                    new("steel", "elastic-modulus", PhysicsPropertyValueStatus.Known,
                        200000000000d, 210000000000d, "Pa", new(),
                        null, new("source:materials", "2026.1", "record:steel-e", "license:example",
                            PhysicsPropertyEvidenceClass.CriticallyEvaluated))
                ])
        ]);
        var supports = StructuralBoundaryConditionSet.Create(model,
        [
            new("bow", "vessel", StructuralDegreeOfFreedom.TranslationX, StructuralConstraintKind.Fixed),
            new("bow", "vessel", StructuralDegreeOfFreedom.TranslationY, StructuralConstraintKind.Fixed),
            new("bow", "vessel", StructuralDegreeOfFreedom.TranslationZ, StructuralConstraintKind.Fixed)
        ]);
        var combinations = StructuralLoadCombinationSet.Create(model,
        [
            new("dead-only", "Dead load only", [new("dead", 1m)])
        ]);
        var releases = StructuralMemberEndReleaseSet.Create(model,
        [new("keel", StructuralMemberEnd.Start, [StructuralDegreeOfFreedom.RotationX])]);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
            [new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m))]);
        return (model, sections, materials, supports, combinations, releases, frames);
    }

    [Fact]
    public void CoherentRevisionPinnedInputsAreAcceptedAsAnInputManifest()
    {
        var input = CreateInputs();
        var manifest = StructuralAnalysisInputManifest.Create("study:baseline",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void StaleDependencyRevisionIsRejected()
    {
        var input = CreateInputs();
        var manifest = StructuralAnalysisInputManifest.Create("study:baseline",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames)
            with { SectionCatalogueRevision = 7 };

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.analysis-input.dependency.pin.mismatch");
    }

    [Fact]
    public void EmptySupportsAndCombinationsAreNotPresentedAsCompleteInputs()
    {
        var input = CreateInputs();
        var supports = StructuralBoundaryConditionSet.Create(input.Model);
        var combinations = StructuralLoadCombinationSet.Create(input.Model);
        var manifest = StructuralAnalysisInputManifest.Create("study:incomplete",
            input.Model, input.Sections, input.Materials, supports, combinations, input.Releases, input.Frames);

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, supports, combinations, input.Releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.analysis-input.boundary-conditions.empty");
        Assert.Contains(result.Issues, x => x.Code == "structure.analysis-input.load-combinations.empty");
    }

    [Fact]
    public void NestedInvalidSectionInputsArePropagated()
    {
        var input = CreateInputs();
        var sections = input.Sections with
        {
            Sections = [input.Sections.Sections[0] with { CrossSectionalAreaSquareMeters = 0m }]
        };
        var manifest = StructuralAnalysisInputManifest.Create("study:invalid",
            input.Model, sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.section.area.invalid");
    }

    [Fact]
    public void StaleMemberEndReleaseRevisionIsRejected()
    {
        var input = CreateInputs();
        var manifest = StructuralAnalysisInputManifest.Create("study:baseline",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames)
            with { MemberEndReleaseRevision = 9 };

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.analysis-input.dependency.pin.mismatch");
    }

    [Fact]
    public void NestedInvalidMemberEndReleaseInputsArePropagated()
    {
        var input = CreateInputs();
        var releases = input.Releases with
        {
            Releases = [input.Releases.Releases[0] with { MemberId = "missing" }]
        };
        var manifest = StructuralAnalysisInputManifest.Create("study:invalid",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, releases, input.Frames);

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.member-release.member.missing");
    }

    [Fact]
    public void StaleCoordinateFrameRevisionIsRejected()
    {
        var input = CreateInputs();
        var manifest = StructuralAnalysisInputManifest.Create("study:baseline",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames)
            with { CoordinateFrameSetRevision = 8 };

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.analysis-input.dependency.pin.mismatch");
    }

    [Fact]
    public void NestedInvalidCoordinateFrameInputsArePropagated()
    {
        var input = CreateInputs();
        var frames = input.Frames with
        {
            Frames = [new("vessel", "missing", new(0m, 0m, 0m, 0m, 0m, 0m, 1m))]
        };
        var manifest = StructuralAnalysisInputManifest.Create("study:invalid",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, frames);

        var result = StructuralAnalysisInputValidator.Validate(manifest, input.Model,
            input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, frames);

        Assert.Contains(result.Issues, x => x.Code == "structure.frames.root.transform.invalid");
    }

    [Fact]
    public void ManifestRevisionAdvancesIndependently()
    {
        var input = CreateInputs();
        var original = StructuralAnalysisInputManifest.Create("study:baseline",
            input.Model, input.Sections, input.Materials, input.Supports, input.Combinations, input.Releases, input.Frames);
        var revised = original.Revise();

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(original.VesselDesignId, revised.VesselDesignId);
        Assert.Equal(original.StructuralModelRevision, revised.StructuralModelRevision);
    }
}
