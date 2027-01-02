// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-223: the story's words are whole. Every quest, scene and choice of <c>quests.json</c> has its lines in both
/// languages, and so has each form of a line for an answer already given.
/// </summary>
public sealed partial class QuestStoryWordingTests
{
    // The scene no quest names: it opens the story.
    private const string Opening = "awakening";

    // Later chapters have the words of a finished goal once their part of the story is written.
    private const int ChaptersWithEveryPart = 5;

    private static readonly QuestCatalog s_chain = QuestCatalog.Embedded;
    private static readonly string[] s_choiceParts = ["ask", "1", "1.leads", "2", "2.leads"];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryQuest_HasItsWordsWhenOfferedAndWhenHandedIn(string language)
    {
        IReadOnlyDictionary<string, string> lines = WordingLines.Written(language);

        IEnumerable<string> keys = Quests().SelectMany(static q => q.Chapter <= ChaptersWithEveryPart
            ? [$"quest.{q.Id}.text", $"quest.{q.Id}.done"]
            : new[] { $"quest.{q.Id}.text" });

        keys.Where(key => !lines.ContainsKey(key)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryScene_HasPagesInOrderAndASpeakerOfTheGameForEach(string language)
    {
        IReadOnlyDictionary<string, string> lines = WordingLines.Written(language);
        string[] scenes = [Opening, .. Quests().Select(static q => q.Scene).Where(static s => s.Length > 0)];
        List<string> wrong = [];

        foreach (string scene in scenes)
        {
            int[] pages = [.. lines.Keys.Select(key => PageKey().Match(key))
                .Where(m => m.Success && m.Groups["scene"].Value == scene)
                .Select(static m => int.Parse(m.Groups["page"].Value, CultureInfo.InvariantCulture))
                .Distinct().Order()];
            if (pages.Length == 0 || !pages.SequenceEqual(Enumerable.Range(1, pages.Length)))
            {
                wrong.Add($"{scene}: pages [{string.Join(", ", pages)}]");
            }

            foreach (int page in pages)
            {
                string key = string.Create(CultureInfo.InvariantCulture, $"scene.{scene}.{page}");
                if (!lines.ContainsKey(key + ".text"))
                {
                    wrong.Add(key + ".text is missing");
                }

                if (!lines.TryGetValue(key + ".speaker", out string? who) || !NpcCatalog.Embedded.TryGetByCode(who, out _))
                {
                    wrong.Add($"{key}.speaker names no NPC: '{who}'");
                }
            }
        }

        wrong.Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryChoice_HasItsQuestionAndBothOptions(string language)
    {
        IReadOnlyDictionary<string, string> lines = WordingLines.Written(language);

        IEnumerable<string> keys = Quests()
            .Where(static q => q.Choice != QuestChoice.None)
            .SelectMany(static q => s_choiceParts.Select(part => $"quest.choice.{ChoiceId(q.Choice)}.{part}"));

        keys.Should().NotBeEmpty();
        keys.Where(key => !lines.ContainsKey(key)).Should().BeEmpty();
    }

    [Fact]
    public void BothLanguages_HaveTheSamePartsPagesAndForms()
    {
        static IEnumerable<string> Story(string language) => WordingLines.Written(language).Keys.Where(IsStory).Order(StringComparer.Ordinal);

        Story("vi").Should().Equal(Story("en"));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryFormForAnAnswer_ComesWithTheFormForTheOther(string language)
    {
        IReadOnlyDictionary<string, string> lines = WordingLines.Written(language);
        string[] forms = [.. lines.Keys.Where(static key => AnswerForm().IsMatch(key))];

        forms.Should().NotBeEmpty();
        forms.Where(key => !lines.ContainsKey(key[..^1] + (key[^1] == '1' ? '2' : '1'))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void NoLineOfTheStory_HasMoreThanThreeSentences(string language) =>
        WordingLines.Written(language)
            .Where(static line => IsStory(line.Key) && SentencesIn(line.Value) > 3)
            .Select(static line => $"{line.Key}: {line.Value}")
            .Should().BeEmpty();

    [Theory]
    [InlineData("One. Two? Three!", 3)]
    [InlineData("...I made this. \"Do not.\" Wait... now", 4)]
    public void SentencesIn_CountsWhereASentenceEnds(string line, int sentences) => SentencesIn(line).Should().Be(sentences);

    private static int SentencesIn(string line) => SentenceEnd().Split(line).Count(static part => part.Any(char.IsLetterOrDigit));

    // A letter's words, a choice or a page of a scene; not a title, a goal or the words of the window itself.
    internal static bool IsStory(string key) => PageKey().IsMatch(key) || LetterKey().IsMatch(key);

    // The name quests.json writes, which the keys use too.
    private static string ChoiceId(QuestChoice choice) =>
        typeof(QuestChoice).GetField(choice.ToString())!.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()!.Name;

    private static IEnumerable<QuestDefinition> Quests() => Enumerable.Range(0, s_chain.Count).Select(static i => s_chain[i]);

    [GeneratedRegex(@"^scene\.(?<scene>[a-z0-9_]+)\.(?<page>\d+)\.(text|speaker)(\.[a-z_]+_[12])?$")]
    private static partial Regex PageKey();

    [GeneratedRegex(@"^quest\.(choice\.[a-z_]+\.(ask|[12](\.leads)?)|[a-z0-9_]+\.(text|text_horn|waiting|done|hint)(\.[a-z_]+_[12])?)$")]
    private static partial Regex LetterKey();

    [GeneratedRegex(@"\.(first_ember|confession|embers|root_fire)_[12]$")]
    private static partial Regex AnswerForm();

    [GeneratedRegex("(?<=[.!?…][\"”]?)\\s+")]
    private static partial Regex SentenceEnd();
}
