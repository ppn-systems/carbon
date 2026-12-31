// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the bounty board says, stops on and does when a contract is handed in.</summary>
[Collection("GameText")]
public sealed class BountyBoardBehaviourTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly AskedKeys _asked = new();
    private readonly WindowRecordStage _stage;

    public BountyBoardBehaviourTests()
    {
        GameText.Current = _asked;
        _stage = new WindowRecordStage();
        _ = _stage.World.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32f));
        _ = _stage.World.Inner.Monsters.Returns(new SyncedMonsterCatalog());
        _ = _stage.World.Inner.Bounties.TryClaim(default, default, default).ReturnsForAnyArgs(true);
    }

    public void Dispose()
    {
        _stage.Dispose();
        GameText.Current = _previous;
    }

    private BountyBoardWindow Window => _stage.Hud.BountyBoardWindow;

    [Fact]
    public void ASealedContract_SaysTheRewardIsOneOfThree()
    {
        this.Hang(Offers());
        _stage.Draw(this.Window, Width, Height, at: 1f);

        _asked.Keys.Should().Contain(["bounty.sealed_title", "bounty.sealed_line", "bounty.one_of_three", "bounty.or", "bounty.accept"]);
    }

    [Theory]
    [InlineData(BountySlotState.Available, 0, 0, true)]
    [InlineData(BountySlotState.Available, 10, 0, false)]
    [InlineData(BountySlotState.Accepted, 0, 3, false)]
    [InlineData(BountySlotState.Completed, 0, 0, true)]
    public void TabOnTheBoard_StopsOnlyOnWhatCanBePressed(BountySlotState third, int turnsUsed, int chosen, bool button)
    {
        this.Hang(Offers(third, turnsUsed));
        this.Window.Choice.Pick(third == BountySlotState.Available ? 0 : third == BountySlotState.Accepted ? chosen : 2);
        HudFocusTargets targets = new();

        this.Window.CollectFocus(targets, _stage.World, Width, Height);

        RectangleF panel = BountyBoardLayout.Panel(Width, Height);
        RectangleF[] expected =
        [
            .. Enumerable.Range(0, 8).Select(i => BountyBoardLayout.Poster(in panel, i)),
            .. button ? [BountyBoardLayout.Button(in panel)] : Array.Empty<RectangleF>(),
            BountyBoardLayout.Close(in panel),
        ];
        Enumerable.Range(0, targets.Count).Select(i => targets[i]).Should().Equal(expected);
    }

    [Fact]
    public void ARefusedHandIn_ShowsNoSeal() => this.HandedIn(Offers(), BountyRefusal.NoRoom).Should().BeNull();

    [Fact]
    public void AnAnsweredHandIn_ShowsTheSeal_ThenTheOfferAgain()
    {
        this.HandedIn(Offers(), BountyRefusal.None).Should().NotBeNull();
        _stage.Draw(this.Window, Width, Height, at: 2f + HandInMoment.Seconds - 0.01f);
        this.Window.HandIn.Shown.Should().NotBeNull();

        _stage.Draw(this.Window, Width, Height, at: 2.01f + HandInMoment.Seconds);

        this.Window.HandIn.Shown.Should().BeNull();
    }

    [Fact]
    public void ANewDay_ShowsNoSeal() => this.HandedIn(Offers() with { DayNumber = 13 }, BountyRefusal.None).Should().BeNull();

    // Presses the claim button of the third contract, draws once unanswered, then takes the server's answer.
    private BountyContractView? HandedIn(BountyBoardView answer, BountyRefusal refusal)
    {
        this.Hang(Offers(BountySlotState.Completed));
        RectangleF panel = BountyBoardLayout.Panel(Width, Height);
        HudWindowInput press = new(BountyBoardLayout.Button(in panel).Center, Width, Height, LeftPressed: true);
        this.Window.HandleInput(_stage.World, in press);
        _stage.Draw(this.Window, Width, Height, at: 1f);
        this.Window.HandIn.Shown.Should().BeNull("no answer has come");

        _ = _stage.World.Inner.Bounties.Board.Returns(answer with { Refusal = refusal });
        _stage.Draw(this.Window, Width, Height, at: 2f);
        return this.Window.HandIn.Shown;
    }

    private void Hang(BountyBoardView board)
    {
        _ = _stage.World.Inner.Bounties.Board.Returns(board);
        if (!this.Window.IsOpen)
        {
            this.Window.Show(1, 1);
        }
    }

    private static BountyBoardView Offers(BountySlotState third = BountySlotState.Available, int turnsUsed = 0) => new(
        12,
        [
            .. Enumerable.Range(0, 8).Select(i => new BountyContractView(
                (byte)i, BountyObjectiveKind.KillOverworldMonster, i == 2 ? third : BountySlotState.Available,
                i == 2 && third != BountySlotState.Available ? (ushort)101 : (ushort)0, 8, 8, 40, 0, 0, 0, 0)),
        ],
        (byte)turnsUsed,
        10);

    // Says every key as itself and keeps which were asked for.
    private sealed class AskedKeys : ILocalizer
    {
        private readonly KeyLocalizer _inner = new();

        public HashSet<string> Keys { get; } = [];

        public string Language => _inner.Language;

        public LocaleInfo Locale => _inner.Locale;

        public LocaleFontFace? Wordmark => null;

        public IReadOnlyList<LocaleInfo> Locales => [];

        public int Version => 1;

        public string Text(string key)
        {
            _ = this.Keys.Add(key);
            return key;
        }

        public bool TryGet(string key, out string text) => _inner.TryGet(key, out text);

        public string Format(string key, params ReadOnlySpan<TextArg> args)
        {
            _ = this.Keys.Add(key);
            return _inner.Format(key, args);
        }

        public string Plural(string key, long count, params ReadOnlySpan<TextArg> args) => _inner.Plural(key, count, args);

        public bool SetLanguage(string code) => false;
    }
}
