using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralMaterialEvidenceTests
{
    private const string MaterialReference = "physics:material:steel";
    private static readonly Guid DesignId = Guid.Parse("a2a52a9c-c7e5-45ac-a875-43cc61f14621");

    private static StructuralModel CreateModel() =>
        StructuralModel.Create(DesignId, 4,
            [new StructuralNode("n1", "Node 1", new("vessel", 0m, 0m, 0m)),
             new StructuralNode("n2", "Node 2", new("vessel", 1m, 0m, 0m))],
            [new StructuralMember("m1", "Keel member", StructuralMemberKind.Keel,
                "n1", "n2", "section:keel", MaterialReference)]);

    private static PhysicsMaterialPropertyFact KnownFact(
        string materialId = "steel",
        string propertyId = "elastic:youngs-modulus",
        PhysicsPropertyConditions? conditions = null) =>
        new(materialId, propertyId, PhysicsPropertyValueStatus.Known,
            200_000_000_000d, 210_000_000_000d, "Pa",
            conditions ?? new(TemperatureKelvin: 293.15d),
            1_000_000_000d,
            new("source:materials-handbook", "2024", "https://example.test/steel",
                "license:reference", PhysicsPropertyEvidenceClass.CriticallyEvaluated));

    private static PhysicsMaterialProfileSnapshot Snapshot(
        params PhysicsMaterialPropertyFact[] facts) =>
        new(MaterialReference,
            new("steel", "definition-3", "steel-room-temperature", "profile-2",
                "0123456789abcdef0123456789abcdef01234567", "0.1.0"),
            facts);

    private static StructuralMaterialEvidenceSet Evidence(
        StructuralModel model,
        params PhysicsMaterialProfileSnapshot[] profiles) =>
        StructuralMaterialEvidenceSet.Create(model, profiles);

    [Fact]
    public void VersionPinnedPhysicsProfileForEveryUsedMaterialReferenceIsAccepted()
    {
        var model = CreateModel();
        var evidence = Evidence(model, Snapshot(KnownFact()));

        var result = StructuralMaterialEvidenceValidator.Validate(model, evidence);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ExplicitUnknownPropertyIsPreservedWithoutInventingZero()
    {
        var model = CreateModel();
        var unknown = new PhysicsMaterialPropertyFact(
            "steel", "mechanical:fatigue-limit", PhysicsPropertyValueStatus.Unknown,
            null, null, "MPa", new(), null,
            new("source:materials-handbook", "2024", "https://example.test/steel",
                "license:reference", PhysicsPropertyEvidenceClass.CriticallyEvaluated));

        var result = StructuralMaterialEvidenceValidator.Validate(model, Evidence(model, Snapshot(unknown)));

        Assert.True(result.IsValid);
        Assert.Null(unknown.MinimumValue);
        Assert.Null(unknown.MaximumValue);
    }

    [Fact]
    public void MissingResolvedProfileIsReportedForUsedMaterialReference()
    {
        var model = CreateModel();

        var result = StructuralMaterialEvidenceValidator.Validate(model, Evidence(model));

        Assert.Contains(result.Issues, issue =>
            issue.Code == "structure.material-evidence.profile.missing" &&
            issue.StructuralMaterialReferenceId == MaterialReference);
    }

    [Fact]
    public void EvidenceMustTargetExactStructuralRevision()
    {
        var model = CreateModel();
        var evidence = Evidence(model, Snapshot(KnownFact())) with { StructuralModelRevision = 2 };

        var result = StructuralMaterialEvidenceValidator.Validate(model, evidence);

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.structure.revision.mismatch");
    }

    [Fact]
    public void KnownPropertyRequiresBothFiniteBoundsAndExplicitProvenance()
    {
        var model = CreateModel();
        var invalid = KnownFact() with
        {
            MaximumValue = null,
            Provenance = new("", "", "", "", PhysicsPropertyEvidenceClass.Measured)
        };

        var result = StructuralMaterialEvidenceValidator.Validate(model, Evidence(model, Snapshot(invalid)));

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.fact.invalid");
    }

    [Fact]
    public void DuplicatePropertyFactsForSameConditionsAreRejected()
    {
        var model = CreateModel();
        var fact = KnownFact();

        var result = StructuralMaterialEvidenceValidator.Validate(
            model, Evidence(model, Snapshot(fact, fact)));

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.fact.duplicate");
    }

    [Fact]
    public void PropertyFactMustBelongToPinnedMaterialIdentity()
    {
        var model = CreateModel();

        var result = StructuralMaterialEvidenceValidator.Validate(
            model, Evidence(model, Snapshot(KnownFact(materialId: "aluminium"))));

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.fact.subject.mismatch");
    }


    [Fact]
    public void ProfileIdentityRequiresImmutablePhysicsSourceCommit()
    {
        var model = CreateModel();
        var snapshot = Snapshot(KnownFact()) with
        {
            Identity = new("steel", "definition-3", "steel-room-temperature", "profile-2",
                "development", "0.1.0")
        };

        var result = StructuralMaterialEvidenceValidator.Validate(model, Evidence(model, snapshot));

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.identity.invalid");
    }

    [Fact]
    public void UnreferencedProfileIsRejectedRatherThanSilentlyAccepted()
    {
        var model = CreateModel();
        var unused = Snapshot(KnownFact()) with
        {
            StructuralMaterialReferenceId = "physics:material:unused"
        };

        var result = StructuralMaterialEvidenceValidator.Validate(model, Evidence(model, unused));

        Assert.Contains(result.Issues,
            issue => issue.Code == "structure.material-evidence.profile.unused");
    }
}
