namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// Identifies one coherent set of revision-pinned structural inputs for a future analysis
/// adapter. This is an input manifest, not a solver request or a claim of solver readiness.
/// </summary>
public sealed record StructuralAnalysisInputManifest(
    string AnalysisId,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int StructuralModelRevision,
    int SectionCatalogueRevision,
    int MaterialEvidenceRevision,
    int BoundaryConditionRevision,
    int LoadCombinationRevision,
    int MemberEndReleaseRevision,
    int CoordinateFrameSetRevision,
    int Revision)
{
    public static StructuralAnalysisInputManifest Create(
        string analysisId,
        StructuralModel model,
        StructuralSectionCatalogue sections,
        StructuralMaterialEvidenceSet materials,
        StructuralBoundaryConditionSet boundaryConditions,
        StructuralLoadCombinationSet loadCombinations,
        StructuralMemberEndReleaseSet memberEndReleases,
        StructuralCoordinateFrameSet coordinateFrames)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(boundaryConditions);
        ArgumentNullException.ThrowIfNull(loadCombinations);
        ArgumentNullException.ThrowIfNull(memberEndReleases);
        ArgumentNullException.ThrowIfNull(coordinateFrames);
        return new(analysisId, model.VesselDesignId, model.VesselDesignRevision, model.Revision,
            sections.Revision, materials.Revision, boundaryConditions.Revision, loadCombinations.Revision,
            memberEndReleases.Revision, coordinateFrames.Revision, 1);
    }

    public StructuralAnalysisInputManifest Revise() => this with { Revision = checked(Revision + 1) };
}

public sealed record StructuralAnalysisInputIssue(string Code, string Message);
public sealed record StructuralAnalysisInputValidation(IReadOnlyList<StructuralAnalysisInputIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Checks that all required authoring inputs are internally valid and pinned to one exact
/// design/model snapshot. It does not assess restraint sufficiency, stability, solver support,
/// physical response, convergence or structural adequacy.
/// </summary>
public static class StructuralAnalysisInputValidator
{
    public static StructuralAnalysisInputValidation Validate(
        StructuralAnalysisInputManifest manifest,
        StructuralModel model,
        StructuralSectionCatalogue sections,
        StructuralMaterialEvidenceSet materials,
        StructuralBoundaryConditionSet boundaryConditions,
        StructuralLoadCombinationSet loadCombinations,
        StructuralMemberEndReleaseSet memberEndReleases,
        StructuralCoordinateFrameSet coordinateFrames)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(boundaryConditions);
        ArgumentNullException.ThrowIfNull(loadCombinations);
        ArgumentNullException.ThrowIfNull(memberEndReleases);
        ArgumentNullException.ThrowIfNull(coordinateFrames);

        var issues = new List<StructuralAnalysisInputIssue>();
        if (string.IsNullOrWhiteSpace(manifest.AnalysisId) || manifest.Revision <= 0)
            issues.Add(new("structure.analysis-input.identity.invalid",
                "Analysis input manifest needs a stable analysis identifier and positive revision."));
        if (manifest.VesselDesignId != model.VesselDesignId ||
            manifest.VesselDesignRevision != model.VesselDesignRevision ||
            manifest.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.analysis-input.model.pin.mismatch",
                "Analysis manifest does not identify the supplied vessel-design and structural-model revisions."));
        if (manifest.SectionCatalogueRevision != sections.Revision ||
            manifest.MaterialEvidenceRevision != materials.Revision ||
            manifest.BoundaryConditionRevision != boundaryConditions.Revision ||
            manifest.LoadCombinationRevision != loadCombinations.Revision ||
            manifest.MemberEndReleaseRevision != memberEndReleases.Revision ||
            manifest.CoordinateFrameSetRevision != coordinateFrames.Revision)
            issues.Add(new("structure.analysis-input.dependency.pin.mismatch",
                "Analysis manifest does not identify the supplied section, material, boundary-condition, load-combination, member-end release and coordinate-frame revisions."));

        if (boundaryConditions.Constraints is null || boundaryConditions.Constraints.Count == 0)
            issues.Add(new("structure.analysis-input.boundary-conditions.empty",
                "An analysis input manifest requires explicit boundary-condition inputs."));
        if (loadCombinations.Combinations is null || loadCombinations.Combinations.Count == 0)
            issues.Add(new("structure.analysis-input.load-combinations.empty",
                "An analysis input manifest requires at least one explicit load combination."));

        foreach (var issue in StructuralModelValidator.Validate(model).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralSectionCatalogueValidator.Validate(model, sections).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralMaterialEvidenceValidator.Validate(model, materials).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralBoundaryConditionValidator.Validate(model, boundaryConditions).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralLoadCombinationValidator.Validate(model, loadCombinations).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralMemberEndReleaseValidator.Validate(model, memberEndReleases).Issues)
            issues.Add(new(issue.Code, issue.Message));
        foreach (var issue in StructuralCoordinateFrameValidator.Validate(model, coordinateFrames).Issues)
            issues.Add(new(issue.Code, issue.Message));

        return new(issues);
    }
}
