// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Names and states that are long in one language keep their room: none runs into its neighbour or is cut.</summary>
[Collection("GameText")]
public sealed class LongNameTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void BountyTracker_TheTargetsName_StopsBeforeTheReadyWord(string language)
    {
        using Spoken spoken = new(language);
        float ready = Width(spoken.Font, GameText.Get("bounty.ready"), UiMetrics.BodyScale);

        float name = BountyTrackerWidget.NameWidth(ready);

        float inside = BountyTrackerWidget.Rect(1280, 0f, 0).Width - 20f;
        (name + ready).Should().BeLessThan(inside);
        name.Should().BeGreaterThan(80f, "the name still says which beast it is");
    }

    [Theory]
    [InlineData("en", "party.offline")]
    [InlineData("vi", "party.offline")]
    [InlineData("en", "party.dead")]
    [InlineData("vi", "party.dead")]
    public void PartyFrame_AMembersState_HasTheRoomItNeeds(string language, string state)
    {
        using Spoken spoken = new(language);

        Width(spoken.Font, GameText.Get(state), UiMetrics.CaptionScale).Should().BeLessThanOrEqualTo(PartyFrameWidget.MaxStatusWidth);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void LoadingScreen_ALongMessage_TakesTwoWholeLines(string language)
    {
        using Spoken spoken = new(language);
        string message = string.Join(' ', Enumerable.Repeat(GameText.Get("singleplayer.status.save_failed"), 2));

        HudTwoLineText lines = new();
        WorldLoadingScene.FitError(lines, spoken.Font, message);
        (string first, string second) = (lines.First, lines.Second);

        second.Should().NotBeEmpty();
        $"{first} {second}".Should().Be(message, "nothing is cut");
        Width(spoken.Font, second, 1f).Should().BeLessThanOrEqualTo(WorldLoadingScene.MessageWidth);
    }

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private sealed class Spoken : System.IDisposable
    {
        private readonly string _previous = GameText.Current.Language;

        public Spoken(string language)
        {
            _ = GameText.Current.SetLanguage(language);
            this.Font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales.Single(l => l.Code == language)));
        }

        public BitmapFont Font { get; }

        public void Dispose()
        {
            this.Font.Dispose();
            _ = GameText.Current.SetLanguage(_previous);
        }
    }
}
