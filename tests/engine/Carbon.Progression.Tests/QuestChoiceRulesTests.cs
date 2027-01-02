// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>The choices of the story (ADR-223 D7, D14) and the story fields a quest must have (D13).</summary>
public sealed class QuestChoiceRulesTests
{
    private const string Plain = """
        "chapter":1,"kind":"Kill","target":"wild_slime","count":1
        """;

    private static readonly QuestCatalog s_chain = QuestCatalog.LoadFromJson(
        $$"""
        {"version":1,"quests":[
          {"id":"ember",{{Plain}},"recommendedLevel":1,"choice":"first_ember"},
          {"id":"plain",{{Plain}},"recommendedLevel":1}]}
        """);

    [Theory]
    [InlineData(0, (byte)0, (byte)0, QuestVerdict.AnswerRefused)]
    [InlineData(0, (byte)0, (byte)1, QuestVerdict.Allowed)]
    [InlineData(0, (byte)0, (byte)2, QuestVerdict.Allowed)]
    [InlineData(0, (byte)0, (byte)3, QuestVerdict.AnswerRefused)]
    [InlineData(0, (byte)2, (byte)0, QuestVerdict.Allowed)]
    [InlineData(0, (byte)2, (byte)1, QuestVerdict.AnswerRefused)]
    [InlineData(1, (byte)0, (byte)0, QuestVerdict.Allowed)]
    [InlineData(1, (byte)0, (byte)1, QuestVerdict.AnswerRefused)]
    public void MayAnswer_TakesAnOptionOnlyWhereOneIsDue(int quest, byte given, byte answer, QuestVerdict verdict)
    {
        QuestAnswers answers = new(given, 0, 0, 0);

        QuestChoiceRules.MayAnswer(s_chain[quest], in answers, answer).Should().Be(verdict);
        QuestChoiceRules.IsDue(s_chain[quest], in answers).Should().Be(quest == 0 && given == 0);
        QuestChoiceRules.IsGiven(s_chain[quest], in answers).Should().Be(quest == 0 && given != 0);
    }

    [Theory]
    [InlineData(QuestChoice.FirstEmber, 2, 0, 0, 0)]
    [InlineData(QuestChoice.Confession, 0, 2, 0, 0)]
    [InlineData(QuestChoice.Embers, 0, 0, 2, 0)]
    [InlineData(QuestChoice.RootFire, 0, 0, 0, 2)]
    public void With_AnswersOneChoice_AndNeverChangesIt(QuestChoice choice, byte ember, byte confession, byte embers, byte rootFire)
    {
        QuestAnswers answers = default(QuestAnswers).With(choice, 2);

        answers.Should().Be(new QuestAnswers(ember, confession, embers, rootFire));
        answers.With(choice, 1).Should().Be(answers);
    }

    [Theory]
    [InlineData(QuestChoice.FirstEmber, (byte)0)]
    [InlineData(QuestChoice.FirstEmber, (byte)3)]
    [InlineData(QuestChoice.None, (byte)1)]
    public void With_NoSuchChoiceOrOption_Throws(QuestChoice choice, byte answer)
    {
        Action with = () => default(QuestAnswers).With(choice, answer);

        with.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("""{"id":"a",PLAIN}""", "recommended level")]
    [InlineData("""{"id":"a",PLAIN,"recommendedLevel":5},{"id":"b",PLAIN,"recommendedLevel":4}""", "recommended level")]
    [InlineData("""{"id":"a",PLAIN,"recommendedLevel":1,"scene":"The Gate"}""", "scene")]
    [InlineData("""{"id":"a",PLAIN,"recommendedLevel":1,"choice":"embers"},{"id":"b",PLAIN,"recommendedLevel":1,"choice":"embers"}""", "choice")]
    [InlineData("""{"id":"a","chapter":1,"kind":"WorldBoss","recommendedLevel":1,"choice":"embers"}""", "choice")]
    public void Load_WithABadStoryField_Fails(string quests, string named)
    {
        ArgumentNullException.ThrowIfNull(quests);
        string json = $$"""{"version":1,"quests":[{{quests.Replace("PLAIN", Plain, StringComparison.Ordinal)}}]}""";

        Action load = () => QuestCatalog.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{named}*");
    }
}
