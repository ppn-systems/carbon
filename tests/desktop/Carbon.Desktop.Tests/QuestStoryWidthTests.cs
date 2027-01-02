// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Window;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A line wraps between words only, so a word wider than its space would be drawn past the edge.</summary>
[Collection(GameTextGroup.Name)]
public sealed class QuestStoryWidthTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void NoWordOfTheStory_IsWiderThanItsNarrowestSpaceAtTheSmallestWindow(string language)
    {
        RectangleF panel = QuestWindowLayout.Panel(DisplayModeRules.MinimumWindowWidth, DisplayModeRules.MinimumWindowHeight);
        RectangleF body = QuestWindowLayout.Body(in panel, speaker: true);
        RectangleF ask = QuestStoryView.AskBody(QuestWindowLayout.Ask(in panel));
        float narrowest = MathF.Min(
            MathF.Min(QuestProse.TextWidth(in body), QuestProse.TextWidth(in ask)),
            QuestWindowLayout.Option(in panel, 0).Width - (UiMetrics.CardInset * 2f));
        ILocalizer previous = GameText.Current;
        try
        {
            Localizer localizer = WordingLines.In(language);
            GameText.Current = localizer;
            using BitmapFont font = TestFonts.Bake(
                new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(localizer.Locales.Single(l => l.Code == language)));
            IEnumerable<string> words = WordingLines.Written(language).Keys
                .Where(QuestStoryWordingTests.IsStory)
                .SelectMany(static key => QuestLetter.Words(key).Split(' ', StringSplitOptions.RemoveEmptyEntries));

            words.Where(word => font.MeasureString(word.AsSpan(), default, UiMetrics.BodyScale).Width > narrowest)
                .Should().BeEmpty("the words wrap to {0}", narrowest);
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
