// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Pets;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Entities.Pets;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the pet window writes is whole, in both languages (prompt 334).</summary>
[Collection(GameTextGroup.Name)]
public sealed class PetWindowTextTests
{
    private static readonly string[] s_states = ["following", "resting", "hidden", "knocked_out"];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryWordOfThePetWindow_FitsItsRoom(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(locale), 1f);
            Check(font);
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static void Check(BitmapFont font)
    {
        PetWindowLayout layout = PetWindowLayout.For(1280, 720);
        string longestState = s_states
            .Select(state => GameText.Get("pets.state." + state)).MaxBy(word => Width(font, word, UiMetrics.CaptionScale))!;
        string standing = GameText.Format("pets.standing", new TextArg("level", 30), new TextArg("state", longestState));
        string pets = File.ReadAllText(Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "config", "pets.json"));
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(pets);
        foreach (System.Text.Json.JsonElement species in document.RootElement.GetProperty("species").EnumerateArray())
        {
            string name = GameText.Get("monster." + species.GetProperty("monster").GetString() + ".name");
            (Width(font, name, UiMetrics.TitleScale) + 8f + Width(font, standing, UiMetrics.CaptionScale))
                .Should().BeLessThanOrEqualTo(layout.Name.Width, name);
        }

        foreach (PetTrait trait in Enum.GetValues<PetTrait>().Where(t => t != PetTrait.None))
        {
            (Width(font, PetText.Trait(trait), UiMetrics.CaptionScale) + 10f + Width(font, PetText.TraitHint(trait), UiMetrics.CaptionScale))
                .Should().BeLessThanOrEqualTo(layout.Trait.Width, PetText.TraitHint(trait));
        }

        Fits(font, GameText.Get("pets.feed.empty_hand"), layout.Reason.Width);
        Fits(font, GameText.Format("pets.free_slots", new TextArg("count", PetWindowLayout.Cells)), layout.FreeLine.Width);
        Fits(font, GameText.Get("pets.button.summon"), layout.Primary.Width - 8f);
        Fits(font, GameText.Get("pets.button.dismiss"), layout.Primary.Width - 8f);
        Fits(font, GameText.Get("pets.button.feed"), layout.Feed.Width - 8f);
        Fits(font, GameText.Get("pets.button.release"), layout.Release.Width - 8f);
        Fits(font, GameText.Get("pets.button.release_confirm"), layout.Release.Width - 8f);
    }

    private static void Fits(BitmapFont font, string text, float room) =>
        Width(font, text, UiMetrics.CaptionScale).Should().BeLessThanOrEqualTo(room, text);

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, scale: scale).Width;
}
