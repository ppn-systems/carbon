// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Scenes.Loading;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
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

        float inside = BountyTrackerWidget.Rect(1280, 0f).Width - 20f;
        (name + ready).Should().BeLessThan(inside);
        name.Should().BeGreaterThan(80f, "the name still says which beast it is");
    }

    [Fact]
    public void BountyTracker_ALongName_IsDrawnClearOfTheReadyWord()
    {
        using Spoken spoken = new("en");
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.Bounties.Board.Returns(new BountyBoardView(
            1, [new BountyContractView(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Completed, 1, 8, 8, 40, 0, 0, 0, 2)]));
        world.Items.Returns(new SyncedItemCatalog());
        world.MonsterIds.Returns([]);
        world.ResolveMonsterNameKey(1).Returns(new string('m', 60));
        HudColumnFit fit = new();
        BountyTrackerWidget tracker = new();
        fit.SetBounties(tracker.Prepare(world, world, world.Bounties, spoken.Font));
        fit.Arrange(100f, 600f, cardAboveTop: 40f);

        sprites.Begin();
        tracker.DrawText(sprites, spoken.Font, world.Bounties, fit, 1280);
        List<(RectangleF Bounds, uint Color)> drawn = BatchContents.TintedSprites(sprites);
        sprites.End();

        float nameEnd = drawn.Where(static q => q.Color == UiPalette.TextPrimary.PackedValue).Max(static q => q.Bounds.Right);
        float readyStart = drawn.Where(static q => q.Color == HudCardColors.Good.PackedValue).Min(static q => q.Bounds.X);
        nameEnd.Should().BeLessThanOrEqualTo(readyStart);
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
        string message = GameText.Get("auth.enter_busy");

        HudTwoLineText lines = new();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        RectangleF line = new(100f, 200f, LoadingMessage.Width, LoadingMessage.LineHeight);

        sprites.Begin();
        LoadingMessage.Draw(sprites, spoken.Font, lines, message, line, UiPalette.TextOutline);
        List<(RectangleF Bounds, uint Color)> drawn = BatchContents.TintedSprites(sprites);
        sprites.End();
        (string first, string second) = (lines.First, lines.Second);

        drawn.Max(static q => q.Bounds.Bottom).Should().BeGreaterThan(line.Bottom, "the second line is drawn under the first");

        second.Should().NotBeEmpty();
        $"{first} {second}".Should().Be(message, "nothing is cut");
        Width(spoken.Font, second, 1f).Should().BeLessThanOrEqualTo(LoadingMessage.Width);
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
