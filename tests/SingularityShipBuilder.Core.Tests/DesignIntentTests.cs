using SingularityShipBuilder.Core.DesignIntent;
using DesignIntentModel = SingularityShipBuilder.Core.DesignIntent.DesignIntent;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class DesignIntentTests
{
    private static readonly IntentQuestion[] Questions =
    [
        new("vessel-purpose", "What should the vessel do?", IntentDepth.Seed, true),
        new("operating-water", "Where will it operate?", IntentDepth.Concept, true),
        new("length", "What is the target length?", IntentDepth.Preliminary, true, "m"),
        new("comfort", "What comfort level is desired?", IntentDepth.Preliminary, false),
        new("laminate-schedule", "What laminate schedule is specified?", IntentDepth.Engineering, true)
    ];

    [Fact]
    public void ReadinessIsEvaluatedAtTheRequestedDepth()
    {
        var intent = DesignIntentModel.Create("A small sailboat")
            .Answer(new("vessel-purpose", "Coastal day sailing"))
            .Answer(new("operating-water", "Protected coastal waters"));

        var concept = IntentCoverageEvaluator.Evaluate(intent, Questions, IntentDepth.Concept);
        var preliminary = IntentCoverageEvaluator.Evaluate(intent, Questions, IntentDepth.Preliminary);

        Assert.True(concept.IsReadyForRequestedDepth);
        Assert.False(preliminary.IsReadyForRequestedDepth);
        Assert.Contains("operating-water", preliminary.MissingRequiredQuestionKeys);
        Assert.Equal(1m, concept.CompletionRatio);
    }

    [Fact]
    public void AnsweringAQuestionCreatesANewRevisionWithoutChangingThePreviousIntent()
    {
        var original = DesignIntentModel.Create("Autonomous catamaran");
        var revised = original.Answer(new("vessel-purpose", "Autonomous electric cruising"));

        Assert.Equal(1, original.Revision);
        Assert.Empty(original.Answers);
        Assert.Equal(2, revised.Revision);
        Assert.Equal("Autonomous electric cruising", revised.Answers["vessel-purpose"].Value);
    }

    [Fact]
    public void OptionalQuestionsDoNotBlockReadiness()
    {
        var intent = DesignIntentModel.Create("Sailboat")
            .Answer(new("vessel-purpose", "Sailing"))
            .Answer(new("operating-water", "Protected coastal waters"));

        var optionalQuestions = new[] { Questions[0], Questions[1], Questions[3] };
        var coverage = IntentCoverageEvaluator.Evaluate(intent, optionalQuestions, IntentDepth.Preliminary);

        Assert.True(coverage.IsReadyForRequestedDepth);
        Assert.Equal("comfort", Assert.Single(coverage.UnansweredOptionalQuestionKeys));
    }

    [Fact]
    public void DuplicateQuestionKeysAreRejected()
    {
        var intent = DesignIntentModel.Create("Test");
        var questions = new[]
        {
            new IntentQuestion("purpose", "Purpose?", IntentDepth.Seed, true),
            new IntentQuestion("purpose", "Another purpose?", IntentDepth.Concept, true)
        };

        Assert.Throws<ArgumentException>(() =>
        {
            _ = IntentCoverageEvaluator.Evaluate(intent, questions, IntentDepth.Concept);
        });
    }
}
