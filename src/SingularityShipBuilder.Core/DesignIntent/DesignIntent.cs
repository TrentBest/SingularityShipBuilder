namespace SingularityShipBuilder.Core.DesignIntent;

/// <summary>
/// Progressive levels of specification. Readiness is always evaluated against an
/// explicitly selected depth; no depth implies universal engineering sufficiency.
/// </summary>
public enum IntentDepth
{
    Seed = 0,
    Concept = 1,
    Preliminary = 2,
    Detailed = 3,
    Engineering = 4
}

public enum IntentAnswerOrigin
{
    UserSpecified,
    Imported,
    Assumed,
    Derived
}

/// <summary>A revisioned collection of design decisions and unresolved intent.</summary>
public sealed record DesignIntent(
    Guid Id,
    string Name,
    int Revision,
    IReadOnlyDictionary<string, IntentAnswer> Answers)
{
    public static DesignIntent Create(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new DesignIntent(Guid.NewGuid(), name.Trim(), 1,
            new Dictionary<string, IntentAnswer>(StringComparer.Ordinal));
    }

    public DesignIntent Answer(IntentAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentException.ThrowIfNullOrWhiteSpace(answer.QuestionKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(answer.Value);

        var answers = Answers.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
        {
            [answer.QuestionKey] = answer
        };
        return this with { Revision = checked(Revision + 1), Answers = answers };
    }

    public DesignIntent ClearAnswer(string questionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(questionKey);
        if (!Answers.ContainsKey(questionKey))
            return this;

        var answers = Answers.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        answers.Remove(questionKey);
        return this with { Revision = checked(Revision + 1), Answers = answers };
    }
}

/// <summary>A discoverable question in a builder's progressive specification path.</summary>
public sealed record IntentQuestion(
    string Key,
    string Prompt,
    IntentDepth Depth,
    bool RequiredForDepth,
    string? Unit = null,
    string? WhyItMatters = null);

public sealed record IntentAnswer(
    string QuestionKey,
    string Value,
    IntentAnswerOrigin Origin = IntentAnswerOrigin.UserSpecified,
    string? Unit = null,
    string? EvidenceReference = null);

public sealed record IntentCoverage(
    IntentDepth RequestedDepth,
    int RequiredQuestionCount,
    int AnsweredRequiredQuestionCount,
    IReadOnlyList<string> MissingRequiredQuestionKeys,
    IReadOnlyList<string> UnansweredOptionalQuestionKeys)
{
    public bool IsReadyForRequestedDepth => MissingRequiredQuestionKeys.Count == 0;

    public decimal CompletionRatio => RequiredQuestionCount == 0
        ? 1m
        : (decimal)AnsweredRequiredQuestionCount / RequiredQuestionCount;
}

/// <summary>
/// Evaluates whether declared intent is complete enough for a chosen workflow depth.
/// It does not certify engineering safety or replace domain-specific analysis.
/// </summary>
public static class IntentCoverageEvaluator
{
    public static IntentCoverage Evaluate(
        DesignIntent intent,
        IEnumerable<IntentQuestion> questions,
        IntentDepth requestedDepth)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(questions);

        var questionList = questions.ToArray();
        if (questionList.Any(question =>
                string.IsNullOrWhiteSpace(question.Key) ||
                string.IsNullOrWhiteSpace(question.Prompt) ||
                !Enum.IsDefined(question.Depth)))
            throw new ArgumentException("Every intent question must have a key, prompt, and recognized depth.", nameof(questions));

        var applicable = questionList
            .Where(question => question.Depth <= requestedDepth)
            .ToArray();

        var duplicate = applicable
            .GroupBy(question => question.Key, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Intent question key '{duplicate.Key}' is duplicated.", nameof(questions));

        var required = applicable.Where(question => question.RequiredForDepth).ToArray();
        var missingRequired = required
            .Where(question => !HasAnswer(intent, question.Key))
            .Select(question => question.Key)
            .ToArray();
        var unansweredOptional = applicable
            .Where(question => !question.RequiredForDepth && !HasAnswer(intent, question.Key))
            .Select(question => question.Key)
            .ToArray();

        return new IntentCoverage(requestedDepth, required.Length,
            required.Length - missingRequired.Length, missingRequired, unansweredOptional);
    }

    private static bool HasAnswer(DesignIntent intent, string key) =>
        intent.Answers.TryGetValue(key, out var answer) &&
        !string.IsNullOrWhiteSpace(answer.Value);
}
