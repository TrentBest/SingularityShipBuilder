using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralModelTests
{
    private static readonly Guid DesignId = Guid.Parse("f13b1a7d-52f5-4f3d-a5cb-3e2a9e2a01b7");

    [Fact]
    public void ValidMemberPanelAndSourcedLoadAreAccepted()
    {
        var nodes = new[]
        {
            new StructuralNode("bow", "Bow", new("vessel", 0m, 0m, 0m)),
            new StructuralNode("stern", "Stern", new("vessel", 8m, 0m, 0m)),
            new StructuralNode("keel", "Keel", new("vessel", 4m, 0m, -1m))
        };
        var model = StructuralModel.Create(DesignId, 3,
            nodes,
            [new StructuralMember("keel-girder", "Keel girder", StructuralMemberKind.Keel,
                "bow", "stern", "section:keel-01", "physics:material:steel@revision-4")],
            [new StructuralPanel("bottom", "Bottom shell", ["bow", "stern", "keel"],
                0.012m, "physics:material:steel@revision-4")],
            [new StructuralLoadCase("still-water", "Still water input",
                [new StructuralNodalLoad("keel", "vessel", 0m, 0m, -12000m,
                    0m, 0m, 0m, StructuralLoadEvidence.Imported, "study:loadcase-17")])]);

        var result = StructuralModelValidator.Validate(model);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingTopologyReferencesAndInvalidPanelThicknessAreReported()
    {
        var model = StructuralModel.Create(DesignId, 1,
            [new StructuralNode("a", "A", new("vessel", 0m, 0m, 0m))],
            [new StructuralMember("m1", "Broken member", StructuralMemberKind.Frame,
                "a", "missing", "", "")],
            [new StructuralPanel("p1", "Broken panel", ["a", "missing"], 0m, "")],
            [new StructuralLoadCase("lc1", "Broken load case",
                [new StructuralNodalLoad("missing", "", 0m, 0m, 0m,
                    0m, 0m, 0m, StructuralLoadEvidence.Imported)])]);

        var result = StructuralModelValidator.Validate(model);

        Assert.Contains(result.Issues, x => x.Code == "structure.member.endpoint.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.member.definition.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.panel.boundary.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.panel.thickness.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.panel.material.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.load.node.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.load.frame.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.load.provenance.missing");
    }

    [Fact]
    public void RevisionPreservesVesselDesignIdentityAndAdvancesStructuralRevision()
    {
        var original = StructuralModel.Create(DesignId, 7);
        var revised = original.Revise(
            [new StructuralNode("n1", "Node 1", new("vessel", 0m, 0m, 0m))],
            [], [], []);

        Assert.Equal(DesignId, revised.VesselDesignId);
        Assert.Equal(7, revised.VesselDesignRevision);
        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
    }


    [Fact]
    public void DistinctNodeIdsAtCoincidentCoordinatesDoNotDefineAMemberLength()
    {
        var model = StructuralModel.Create(DesignId, 1,
            [
                new StructuralNode("start", "Start", new("vessel", 2m, 3m, 4m)),
                new StructuralNode("end", "End", new("vessel", 2m, 3m, 4m))
            ],
            [new StructuralMember("zero-span", "Zero-span member", StructuralMemberKind.Frame,
                "start", "end", "section:frame", "physics:material:steel")]);

        var result = StructuralModelValidator.Validate(model);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.member.geometry.zero-length");
    }

    [Fact]
    public void DuplicateStructuralIdentifiersAreReported()
    {
        var node = new StructuralNode("n1", "Node", new("vessel", 0m, 0m, 0m));
        var model = StructuralModel.Create(DesignId, 1, [node, node]);

        var result = StructuralModelValidator.Validate(model);

        Assert.Contains(result.Issues, x => x.Code == "structure.node.duplicate");
    }

    [Fact]
    public void MembersPanelsAndLoadsCannotMixFramesWithoutATransformContract()
    {
        var nodes = new[]
        {
            new StructuralNode("a", "A", new("vessel", 0m, 0m, 0m)),
            new StructuralNode("b", "B", new("local", 1m, 0m, 0m)),
            new StructuralNode("c", "C", new("vessel", 0m, 1m, 0m))
        };
        var model = StructuralModel.Create(DesignId, 1, nodes,
            [new StructuralMember("m1", "Cross-frame member", StructuralMemberKind.Frame,
                "a", "b", "section:1", "material:1")],
            [new StructuralPanel("p1", "Cross-frame panel", ["a", "b", "c"],
                0.01m, "material:1")],
            [new StructuralLoadCase("lc1", "Cross-frame load",
                [new StructuralNodalLoad("a", "local", 1m, 0m, 0m,
                    0m, 0m, 0m, StructuralLoadEvidence.UserSpecified)])]);

        var result = StructuralModelValidator.Validate(model);

        Assert.Contains(result.Issues, x => x.Code == "structure.member.frame.mismatch");
        Assert.Contains(result.Issues, x => x.Code == "structure.panel.frame.mismatch");
        Assert.Contains(result.Issues, x => x.Code == "structure.load.frame.mismatch");
    }
}
