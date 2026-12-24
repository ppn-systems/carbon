// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.Text;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of player-to-player trade (ADR-059): the pushed state, the request notice and the window layout.</summary>
public sealed class PlayerTradeClientTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ToView_SplitsMineAndTheirs_AndKeepsForgeEnchantAndDurability()
    {
        using PlayerTradeStatus pkt = new()
        {
            SessionId = 9,
            Phase = PlayerTradePhase.Locked,
            PartnerNetworkId = 77,
            PartnerName = "Bob",
            Revision = 4,
            ConfirmCountdownMs = 2500,
            TradeFlags = PlayerTradeStatus.FlagMyLocked | PlayerTradeStatus.FlagTheirLocked | PlayerTradeStatus.FlagTheirConfirmed,
            MyGold = 120,
            TheirGold = 5,
            MyLineCount = 1,
            BagSlots = [3, 7],
            ItemIds = [11, 22],
            Quantities = [1, 40],
            Durabilities = [37.5f, 0f],
            UpgradeLevels = [7, 0],
            EnchantLines = [0x0302_0105UL, 0UL],
            EnchantCounts = [2, 0],
        };

        PlayerTradeView view = PlayerTradeSession.ToView(pkt, s_now);

        view.MyLines.Should().ContainSingle().Which.Should().Be(new PlayerTradeLineView(3, new(11, 1, Durability: 37.5f, UpgradeLevel: 7, Enchantments: new ItemEnchantments(0x0302_0105UL, 2))));
        view.TheirLines.Should().ContainSingle().Which.Item.Quantity.Should().Be(40);
        (view.MyLocked, view.TheirLocked, view.MyConfirmed, view.TheirConfirmed).Should().Be((true, true, false, true));
        view.ConfirmSecondsLeft(s_now).Should().BeApproximately(2.5f, 0.001f);
        view.CanConfirm(s_now).Should().BeFalse("the countdown is still running");
        view.CanConfirm(s_now.AddSeconds(2.6)).Should().BeTrue();
        view.IsWindowOpen.Should().BeTrue();
    }

    [Fact]
    public void Invites_ReplaceTheSameRequester_AndLeaveWhenTheRequestEnds()
    {
        PlayerTradeSession session = new(() => null, new FixedClock(s_now));
        using PlayerTradeInvite first = new() { RequesterNetworkId = 5, RequesterName = "Alice", ExpiresInSeconds = 20 };
        using PlayerTradeInvite again = new() { RequesterNetworkId = 5, RequesterName = "Alice", ExpiresInSeconds = 20 };
        using PlayerTradeInvite other = new() { RequesterNetworkId = 6, RequesterName = "Carol", ExpiresInSeconds = 20 };
        session.OnInvite(first);
        session.OnInvite(again);
        session.OnInvite(other);
        session.Invites.Select(static i => i.RequesterNetworkId).Should().Equal([5UL, 6UL], "a repeated request replaces the old one");
        session.Invites[0].ExpiresAt.Should().Be(s_now.AddSeconds(20));

        using PlayerTradeStatus timedOut = new() { SessionId = 3, Phase = PlayerTradePhase.Closed, Result = PlayerTradeResult.TimedOut, PartnerNetworkId = 5 };
        session.OnStatus(timedOut);
        session.Invites.Should().ContainSingle().Which.RequesterNetworkId.Should().Be(6UL);
        session.LastEnd.Should().Be((PlayerTradeResult.TimedOut, s_now));
        session.TryRespond(6, accept: true).Should().BeFalse("nothing is sent without a connection");
        session.Invites.Should().BeEmpty("answering removes the notice at once");
    }

    [Fact]
    public void Status_OpensAndClosesTheTrade_ARefusalDoesNotCloseAnOpenTrade()
    {
        PlayerTradeSession session = new(() => null, new FixedClock(s_now));
        using PlayerTradeStatus open = new() { SessionId = 3, Phase = PlayerTradePhase.Open, PartnerNetworkId = 5, PartnerName = "Alice" };
        session.OnStatus(open);
        session.Active.Should().NotBeNull();

        using PlayerTradeStatus refused = new() { SessionId = 0, Phase = PlayerTradePhase.Closed, Result = PlayerTradeResult.RateLimited };
        session.OnStatus(refused);
        session.Active.Should().NotBeNull("a refused request elsewhere leaves the open trade alone");

        using PlayerTradeStatus done = new() { SessionId = 3, Phase = PlayerTradePhase.Closed, Result = PlayerTradeResult.Completed, PartnerNetworkId = 5 };
        session.OnStatus(done);
        session.Active.Should().BeNull();
        session.LastEnd.Result.Should().Be(PlayerTradeResult.Completed);
    }

    [Theory]
    [InlineData("Bob", 10, 0f, 0, 3)]
    [InlineData("Maximilian_the_Long", 8, 0f, 0, 8)]
    [InlineData("Maximilian_the_Long", 8, 2.0f, 3, 8)]
    public void Marquee_ShowsShortNamesWhole_AndSlidesLongOnes(string text, int fits, float time, int expectedStart, int expectedLength)
    {
        (int start, int length) = MarqueeText.Window(text, fits, time);
        (start, length).Should().Be((expectedStart, expectedLength));
    }

    [Fact]
    public void Marquee_ReachesTheEndAndComesBack()
    {
        const string Name = "Maximilian_the_Long";
        HashSet<int> starts = [];
        for (float t = 0f; t < 30f; t += MarqueeText.StepSeconds)
        {
            (int start, int length) = MarqueeText.Window(Name, 8, t);
            (start + length).Should().BeLessThanOrEqualTo(Name.Length);
            starts.Add(start);
        }

        starts.Should().Contain(0).And.Contain(Name.Length - 8, "every character scrolls into view");
    }

    [Fact]
    public void Layout_EveryControlHitsItself_AndNothingOverlaps()
    {
        const int W = 1280;
        const int H = 720;
        (float ox, float oy) = PlayerTradeLayout.Origin(W, H);
        List<(RectangleF Rect, PlayerTradeTarget Target, int Index)> controls = [];
        for (int i = 0; i < 9; i++)
        {
            controls.Add((PlayerTradeLayout.OfferRect(ox, oy, mine: true, i), PlayerTradeTarget.MyOffer, i));
            controls.Add((PlayerTradeLayout.OfferRect(ox, oy, mine: false, i), PlayerTradeTarget.TheirOffer, i));
        }

        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            controls.Add((PlayerTradeLayout.GoldChipRect(ox, oy, i), PlayerTradeTarget.GoldChip, i));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            controls.Add((PlayerTradeLayout.BagRect(ox, oy, i), PlayerTradeTarget.Bag, i));
        }

        controls.Add((PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Lock), PlayerTradeTarget.Lock, -1));
        controls.Add((PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm), PlayerTradeTarget.Confirm, -1));
        controls.Add((PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Cancel), PlayerTradeTarget.Cancel, -1));

        RectangleF panel = new(ox, oy, PlayerTradeLayout.PanelW, PlayerTradeLayout.PanelH);
        foreach ((RectangleF rect, PlayerTradeTarget target, int index) in controls)
        {
            Vector2 centre = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
            PlayerTradeLayout.HitTest(centre, W, H, out int hitIndex).Should().Be(target);
            hitIndex.Should().Be(index);
            (rect.X >= panel.X && rect.Right <= panel.Right && rect.Y >= panel.Y && rect.Bottom <= panel.Bottom).Should().BeTrue($"{target} {index} sits inside the window");
        }

        for (int a = 0; a < controls.Count; a++)
        {
            for (int b = a + 1; b < controls.Count; b++)
            {
                Overlaps(controls[a].Rect, controls[b].Rect).Should().BeFalse($"{controls[a].Target} {controls[a].Index} and {controls[b].Target} {controls[b].Index} must not overlap");
            }
        }

        PlayerTradeLayout.GoldRect(ox, oy, mine: true).Bottom.Should().BeLessThanOrEqualTo(PlayerTradeLayout.GoldChipRect(ox, oy, 0).Y);
        Overlaps(PlayerTradeLayout.GoldRect(ox, oy, mine: true), PlayerTradeLayout.OfferRect(ox, oy, mine: true, 8)).Should().BeFalse();
    }

    [Fact]
    public void InviteNotice_SitsDirectlyAboveTheMinimap_WhichMovesDownForIt()
    {
        const float Inset = PlayerTradeInviteWidget.ColumnInset;
        RectangleF notice = PlayerTradeInviteWidget.Rect(1280);
        RectangleF minimap = HudColumnLayout.GetMinimapFrameRect(1280, Inset);
        (notice.X, notice.Width).Should().Be((minimap.X, minimap.Width), "the notice spans the minimap column");
        notice.Y.Should().Be(HudColumnLayout.GetMinimapFrameRect(1280).Y, "it takes the minimap's place at the top");
        (minimap.Y - notice.Bottom).Should().Be(HudColumnLayout.Gap, "the minimap sits one gap below the notice");
        Overlaps(notice, minimap).Should().BeFalse("the notice does not cover the map");
        HudColumnLayout.GetClockRect(1280, showMinimap: true, Inset).Y.Should().Be(HudColumnLayout.GetClockRect(1280, showMinimap: true).Y + Inset, "the whole column moves down");
        HudColumnLayout.GetToastTop(1280, showMinimap: true, statusRows: 1, Inset).Should().Be(HudColumnLayout.GetToastTop(1280, showMinimap: true, statusRows: 1) + Inset);
        notice.Contains(new Vector2(PlayerTradeInviteWidget.AcceptRect(1280).X + 1f, PlayerTradeInviteWidget.AcceptRect(1280).Y + 1f)).Should().BeTrue();
        PlayerTradeInviteWidget.DeclineRect(1280).Right.Should().BeLessThanOrEqualTo(notice.Right);
        PlayerTradeInviteWidget.NameRect(1280).Right.Should().BeLessThan(PlayerTradeInviteWidget.AcceptRect(1280).X);
    }

    [Fact]
    public void PlayerTargets_KeepTheThreeLatest_FocusedFirst_AndCycle()
    {
        HudUiState state = new();
        state.FocusPlayerTarget(1);
        state.FocusPlayerTarget(2);
        state.FocusPlayerTarget(3);
        state.FocusPlayerTarget(4);
        state.PlayerTargets.Should().Equal([4UL, 3UL, 2UL]);
        state.FocusPlayerTarget(2);
        state.PlayerTargets.Should().Equal([2UL, 4UL, 3UL]);
        state.CyclePlayerTarget();
        state.PlayerTargets.Should().Equal([4UL, 3UL, 2UL]);
    }

    [Theory]
    [InlineData("en.ini")]
    [InlineData("vi.ini")]
    public void EveryTradeEnd_HasALocalizedToast(string file)
    {
        string[] lines = File.ReadAllLines(Path.Combine(FindRepoRoot(), "resources", "localization", file));
        int start = Array.IndexOf(lines, "[player_trade]");
        start.Should().BeGreaterThanOrEqualTo(0);
        int end = Array.FindIndex(lines, start + 1, static l => l.StartsWith('['));
        HashSet<string> keys = [.. lines[(start + 1)..(end < 0 ? lines.Length : end)]
            .Where(static l => l.Contains('=', StringComparison.Ordinal))
            .Select(static l => "player_trade." + l[..l.IndexOf('=', StringComparison.Ordinal)].Trim())];
        foreach (PlayerTradeResult result in Enum.GetValues<PlayerTradeResult>().Where(static r => r != PlayerTradeResult.None))
        {
            keys.Should().Contain(PlayerTradeInteraction.ResultKey(result));
        }

        keys.Should().Contain(["player_trade.icon.trade", "player_trade.icon.whisper", "player_trade.icon.friend", "player_trade.icon.guild", "player_trade.request_sent"]);
    }

    [Theory]
    [InlineData("en.ini", "soon")]
    [InlineData("vi.ini", "sắp có")]
    public void TargetFrameActions_ThatWork_AreNotLabelledAsComing(string file, string coming)
    {
        IEnumerable<string> labels = File.ReadAllLines(Path.Combine(FindRepoRoot(), "resources", "localization", file))
            .SkipWhile(static l => l != "[player_trade]")
            .Skip(1)
            .TakeWhile(static l => !l.StartsWith('['))
            .Where(static l => l.StartsWith("icon.", StringComparison.Ordinal));

        labels.Should().HaveCount(4).And.NotContain(l => l.Contains(coming, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Overlaps(RectangleF a, RectangleF b) =>
        a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Carbon.slnx not found above the test output directory.");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
