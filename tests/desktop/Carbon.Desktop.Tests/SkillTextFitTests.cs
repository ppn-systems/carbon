// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character.Skills;
using System;
using System.Globalization;
using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the page of both skill windows writes is whole, in both languages, for every skill.</summary>
[Collection(GameTextGroup.Name)]
public sealed class SkillTextFitTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void SkillPage_NameKindAndSummary_AreReadWhole(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            SkillWindowLayout layout = SkillWindowLayout.For(1280, 720, strip: true);

            foreach (SkillDefinition skill in SkillBookCatalog.Embedded.All.ToArray())
            {
                string name = GameText.Get("skill." + skill.Code + ".name");
                FitsTwoLines(font, name, layout.Name.Width, UiMetrics.TitleScale).Should().BeTrue($"{name} stands on two lines of the page");

                string summary = GameText.Get("skill." + skill.Code + ".summary");
                FitsTwoLines(font, summary, layout.Summary.Width, UiMetrics.CaptionScale).Should().BeTrue(
                    string.Create(CultureInfo.InvariantCulture, $"{summary} stands on two lines of {layout.Summary.Width:F0}"));
            }

            foreach (string kind in new[] { "hud.skills.kind_active", "hud.skills.kind_passive" })
            {
                font.MeasureString(GameText.Get(kind), scale: UiMetrics.CaptionScale).Width.Should().BeLessThanOrEqualTo(layout.Kind.Width, kind);
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static bool FitsTwoLines(BitmapFont font, string text, float room, float scale)
    {
        bool Fits(string line) => font.MeasureString(line, scale: scale).Width <= room;

        if (Fits(text))
        {
            return true;
        }

        for (int i = text.IndexOf(' ', StringComparison.Ordinal); i >= 0; i = text.IndexOf(' ', i + 1))
        {
            if (Fits(text[..i]) && Fits(text[(i + 1)..]))
            {
                return true;
            }
        }

        return false;
    }

    private static BitmapFont Bake(string code)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
        return TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale), 1f);
    }
}
