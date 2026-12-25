// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the cards of both skill windows write is whole, in both languages, for every skill.</summary>
[Collection(GameTextGroup.Name)]
public sealed class SkillTextFitTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void SkillCard_NameAndSummary_AreReadWhole(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(1280, 720);
            RectangleF text = ClassSkillsLayout.GetCardTextRect(in layout, 0);
            float beforeButton = ClassSkillsLayout.GetTrainButtonRect(in layout, 0).X - text.X - UiMetrics.Space1;
            SkillTrainingConfig training = ProgressionConfig.LoadShippedDefaults().SkillTraining;

            foreach (SkillDefinition skill in SkillBookCatalog.Embedded.All.ToArray())
            {
                string name = GameText.Format(
                    "hud.skills.rank_line",
                    new TextArg("name", GameText.Get("skill." + skill.Code + ".name")),
                    new TextArg("rank", skill.MaxRank),
                    new TextArg("max", skill.MaxRank));
                training.TryGetScaled(skill.MaxRank, skill.TrainingTier, out ulong power, out _, out _, out _, out _).Should().BeTrue();
                string note = GameText.Format("hud.skills.req_power", new TextArg("power", PowerNumberFormatter.FormatCompact(power)));
                float noteWidth = font.MeasureString(note, scale: UiMetrics.CaptionScale).Width;

                font.MeasureString(name, scale: UiMetrics.BodyScale).Width.Should().BeLessThanOrEqualTo(text.Width - noteWidth - UiMetrics.Space2, name);
                font.MeasureString(name, scale: UiMetrics.BodyScale).Width.Should().BeLessThanOrEqualTo(beforeButton, name);

                string summary = GameText.Get("skill." + skill.Code + ".summary");
                FitsTwoLines(font, summary, text.Width).Should().BeTrue(
                    string.Create(CultureInfo.InvariantCulture, $"{summary} stands on two lines of {text.Width:F0}"));
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static bool FitsTwoLines(BitmapFont font, string text, float room)
    {
        bool Fits(string line) => font.MeasureString(line, scale: UiMetrics.CaptionScale).Width <= room;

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
        return TrueTypeFontLoader.CreateFont(
            TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(locale, GameFontLoader.TryFindFontsDirectory()!), UnicodeGlyphRanges.LatinFull, 1f),
            Substitute.For<ITexture>(),
            1f);
    }
}
