// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The bottom of the screen: one vitals grid, slots that answer and a chat that steps back.</summary>
public sealed class BottomBarsTests : IDisposable
{
    private readonly SubstituteWorldSession _session = new();

    public void Dispose() => ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void VitalsLayout_BarsAndTiles_ShareOneRectangle()
    {
        VitalsLayout r = VitalsLayout.At(100f, 200f);

        HudBarLayout.VitalsClusterWidth.Should().Be(526f);
        r.Hp.Should().Be(new RectangleF(100f, 200f, 230f, 18f));
        r.Mp.Should().Be(new RectangleF(336f, 200f, 230f, 18f));
        r.Stamina.Should().Be(new RectangleF(100f, 221f, 466f, 6f));
        r.Food.Should().Be(new RectangleF(572f, 200f, 24f, 27f));
        r.Rest.Should().Be(new RectangleF(602f, 200f, 24f, 27f));
        r.Stamina.Right.Should().Be(r.Mp.Right);
        r.Pill(400f).Right.Should().Be(r.Rest.Right);
        r.Pill(400f).Width.Should().Be(128f);
        r.Pill(400f).Bottom.Should().BeLessThan(r.Rest.Y);
    }

    [Fact]
    public void BottomOfTheScreen_At1280x720_NothingOverlaps()
    {
        VitalsLayout r = VitalsLayout.At(HudBarLayout.GetVitalsStartX(1280), HudBarLayout.GetVitalsTop(720));
        List<RectangleF> parts = [r.Hp, r.Mp, r.Stamina, r.Food, r.Rest, r.Pill(128f)];
        parts.Add(HudBarLayout.GetSkillBarFrameRect(1280, 720));
        parts.Add(ChatPanelLayout.GetPanelRect(1280, 720));
        parts.AddRange(Enumerable.Range(0, SlotReactions.HotbarSlots).Select(i => HotbarWidget.SlotRect(i, selected: i, 1280, 720)));

        for (int i = 0; i < parts.Count; i++)
        {
            parts[i].Bottom.Should().BeLessThanOrEqualTo(720f);
            for (int j = i + 1; j < parts.Count; j++)
            {
                parts[i].Intersects(parts[j]).Should().BeFalse($"part {i} {parts[i]} and part {j} {parts[j]} are apart");
            }
        }
    }

    [Fact]
    public void ObserveHotbar_GainsOnlyWhatWasAdded_AndNothingOnTheFirstLook()
    {
        SlotReactions reactions = new();
        uint[] ids = new uint[9];
        int[] counts = new int[9];
        ids[0] = 7U;
        counts[0] = 5;
        Look(reactions, 0f, ids, counts);
        reactions.TryGain(0, reduceMotion: false, out _, out _, out _).Should().BeFalse("what the player joins with is no gain");

        counts[0] = 8;
        Look(reactions, 2f, ids, counts);
        reactions.TryGain(0, reduceMotion: false, out int amount, out _, out _).Should().BeTrue();
        amount.Should().Be(3);

        ids[1] = 7U;
        counts[1] = 8;
        ids[0] = 0U;
        counts[0] = 0;
        Look(reactions, 4f, ids, counts);
        reactions.TryGain(1, reduceMotion: false, out _, out _, out _).Should().BeFalse("a moved stack is no gain");
    }

    [Fact]
    public void Press_SinksTheIcon_AndUnderReducedMotionOnlyTheRingStands()
    {
        SlotReactions reactions = new();
        reactions.Step(0f);
        reactions.Press(2);
        reactions.Step(SlotReactions.PressDownSeconds);

        reactions.IconScale(2, reduceMotion: false).Should().BeApproximately(0.92f, 0.001f);
        reactions.IconScale(2, reduceMotion: true).Should().Be(1f);
        reactions.TryPressRing(2, reduceMotion: true, out float grow, out _).Should().BeTrue();
        grow.Should().Be(3f);
        reactions.Step(1f);
        reactions.TryPressRing(2, reduceMotion: false, out _, out _).Should().BeFalse();
        reactions.IconScale(2, reduceMotion: false).Should().Be(1f);
    }

    [Fact]
    public void ObserveSkill_ACooldownThatEnds_PopsThatSkillSlotAndNoHotbarSlot()
    {
        SlotReactions reactions = new();
        reactions.Step(0f);
        reactions.ObserveSkill(1, 4, 3f);
        reactions.Step(1f);
        reactions.ObserveSkill(1, 4, 0f);

        reactions.ReadyWhite(1, reduceFlashes: false).Should().Be(1f, "the icon is white first");
        reactions.ReadyWhite(1, reduceFlashes: true).Should().Be(0.35f);
        reactions.ReadyPop(1, reduceMotion: false).Should().Be(1f);
        reactions.TryReadyRing(1, reduceFlashes: false, out _).Should().BeFalse();

        reactions.Step(1f + SlotReactions.ReadyWhiteSeconds);

        reactions.ReadyWhite(1, reduceFlashes: false).Should().Be(0f);
        reactions.ReadyPop(1, reduceMotion: false).Should().BeApproximately(1.12f, 0.001f);
        reactions.ReadyPop(1, reduceMotion: true).Should().Be(1f);
        reactions.TryReadyRing(1, reduceFlashes: false, out float alpha).Should().BeTrue();
        alpha.Should().BeApproximately(1f, 0.001f);
        reactions.TryReadyRing(1, reduceFlashes: true, out float faint).Should().BeTrue();
        faint.Should().BeApproximately(0.35f, 0.001f);
        reactions.TryReadyRing(0, reduceFlashes: false, out _).Should().BeFalse();
    }

    [Fact]
    public void Reactions_SteadyFrame_AllocateNothing()
    {
        SlotReactions reactions = new();
        uint[] ids = new uint[9];
        int[] counts = new int[9];
        ids[0] = 7U;
        counts[0] = 5;
        Look(reactions, 0f, ids, counts);

        int i = 0;
        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, call =>
        {
            i++;
            counts[0] = 5 + (i % 3);
            Look(reactions, i * 0.1f, ids, counts);
            reactions.ObserveSkill(0, 4, i % 2);
            _ = reactions.IconScale(0, reduceMotion: false);
            _ = reactions.TryGain(0, reduceMotion: false, out _, out _, out _);
        });

        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(0.1f, 2)]
    [InlineData(0.5f, 4)]
    [InlineData(1f, 6)]
    public void CooldownSweep_Outline_RunsClockwiseFromTheHandBackToTwelve(float share, int expected)
    {
        RectangleF slot = new(0f, 0f, 40f, 40f);
        Span<Vector2> points = stackalloc Vector2[CooldownSweep.MaxPoints];

        int count = CooldownSweep.Outline(in slot, share, points);

        count.Should().Be(expected);
        (count - 1).Should().BeLessThanOrEqualTo(CooldownSweep.MaxTriangles);
        if (count > 0)
        {
            points[count - 1].X.Should().BeApproximately(20f, 0.001f);
            points[count - 1].Y.Should().BeApproximately(0f, 0.001f);
        }
    }

    [Fact]
    public void HitShake_DiesAwayWithinItsTime()
    {
        MeterSmoothing.HitShake(MeterSmoothing.HitShakeSeconds / 12f).Should().BeInRange(2f, 3f);
        MeterSmoothing.HitShake(MeterSmoothing.HitShakeSeconds).Should().Be(0f);
    }

    [Fact]
    public void VitalsDisplayState_AHit_DropsTheFillAtOnce_AndHoldsTheLostPartForItsFlash()
    {
        VitalsDisplayState display = new();
        display.Reset(new VitalsRatios(1f, 1f, 1f, 1f, 1f));

        display.Step(new VitalsRatios(0.5f, 1f, 1f, 1f, 1f), 0.016f);
        display.Hp.Should().Be(0.5f);
        display.HpGhost.Should().Be(1f);
        display.HitAge.Should().Be(0f);
        display.Step(new VitalsRatios(0.5f, 1f, 1f, 1f, 1f), 0.05f);
        display.HpGhost.Should().Be(1f, "the flash is not over");
        display.Step(new VitalsRatios(0.5f, 1f, 1f, 1f, 1f), 0.1f);
        display.HpGhost.Should().BeLessThan(1f);
    }

    [Fact]
    public void Chat_WithoutItsBox_LetsClicksAndTheWheelThrough()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" });
        state.Step(0.016f, hovered: false);
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);
        Vector2 onTheLines = new(panel.X + 20f, ChatPanelLayout.GetLinesBottom(in panel) - 5f);

        widget.HandleClick(new SilentChatSession(), onTheLines, 1280, 720).Should().BeFalse();
        widget.HandleScroll(-1, onTheLines, 1280, 720).Should().BeFalse();

        state.Step(0.016f, hovered: true);
        widget.HandleClick(new SilentChatSession(), onTheLines, 1280, 720).Should().BeTrue();
        widget.HandleScroll(-1, onTheLines, 1280, 720).Should().BeTrue();
    }

    [Fact]
    public void UnreadChip_SumsTheTabs_AndIsAbsentWhenNothingWaits()
    {
        ChatPanelState state = new();
        ChatUnreadChip chip = new(state);
        Span<char> digits = stackalloc char[4];
        chip.Format(digits).Should().Be(0);

        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" });
        state.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderName = "Bao", Text = "hi" });

        digits[..chip.Format(digits)].ToString().Should().Be("2");
    }

    [Fact]
    public void UnreadChip_NamesTheKeyThatOpensTheChat_AndEnterOnlyOnTheWhisperTab()
    {
        ChatPanelState state = new();
        ChatUnreadChip chip = new(state);

        chip.KeyName.Should().Be(GameText.CompactKeyName(GameAction.Chat)).And.NotBe(GameText.Get("settings.key.confirm"));
        state.SelectTab(ChatTab.Whisper);
        chip.KeyName.Should().Be(GameText.Get("settings.key.confirm"));
    }

    [Fact]
    public void UnreadChip_LinesSeenInTheBoxOnAll_AreReadOnEveryTab()
    {
        ChatPanelState state = new();
        ChatUnreadChip chip = new(state);
        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hi" });

        state.BeginTyping();
        state.Step(0.016f, hovered: false);
        state.InputLine.Cancel();
        state.Step(1f, hovered: false);

        chip.Unread.Should().Be(0);
    }

    [Fact]
    public void Step_TheBoxCloses_TheScrollGoesBackToTheNewestRow()
    {
        ChatPanelState state = new();
        state.View.Scroll(4);

        state.Step(0.016f, hovered: true);
        state.View.ScrollRows.Should().Be(4);
        state.Step(0.016f, hovered: false);
        state.View.ScrollRows.Should().Be(0);
    }

    [Fact]
    public void Chat_AnOpenOfferUnderAFadedLine_StandsWhereTheBoxShowsIt_AndTakesTheClick()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 7U });
        ChatLine later = new() { Channel = ChatChannel.World, SenderName = "Bao", Text = "hi" };
        state.Add(later);
        state.Step(ChatBox.IdleFadeSeconds + ChatBox.FadeSeconds + 1f, hovered: false);
        widget.EnsureRows(static text => text.Length * 7f, 340f);
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);

        widget.Quiet.Collect(in panel);

        widget.Quiet.DistanceOf(0).Should().Be(1, "the faded line under the offer leaves its gap");
        RectangleF buttons = widget.Quiet.GetRowRect(in panel, 0);
        state.Step(0.016f, hovered: true);
        RectangleF log = ChatPanelLayout.GetLogRect(ChatPanelLayout.GetBoxRect(in panel, widget.Rows.Count * 14f));
        RectangleF accept = ChatLogPainter.GetOfferButtonRect(in log, buttons.Y, accept: true);
        RecordingAnswers session = new();
        widget.HandleClick(session, new Vector2(accept.X + 5f, accept.Y + 5f), 1280, 720).Should().BeTrue();
        session.Answered.Should().Equal((7U, true));
        (log.Bottom - buttons.Y).Should().Be(2f * buttons.Height, "it is the second row from the foot in the box too");
    }

    [Theory]
    [InlineData(0.4f, 0)]
    [InlineData(0.2f, 1)]
    [InlineData(0.05f, 2)]
    public void Hotbar_WearBar_TakesTheColourOfTheRepairRules(float share, int band)
    {
        IWorldSession world = QuietWorld.For<IWorldSession>();
        SyncedItemCatalog catalog = new();
        ItemArchetype tool = catalog.Rules.Items.All.ToArray().First(a => a.MaxDurability > 0f);
        world.Items.Returns(catalog);
        world.GetInventorySlot(0).Returns(new ItemSlot(tool.Id, 1, Durability: tool.MaxDurability * share));
        ItemSlot held = world.GetInventorySlot(0);
        ItemCellState state = ItemCellState.Of(catalog.Rules, in held);

        ColorRgba expected = band == 0 ? UiPalette.StaminaFill : band == 1 ? UiPalette.DurabilityLowFill : UiPalette.HpFill;
        state.Wear.Should().NotBeNull();
        state.Wear!.Value.Color.Should().Be(expected);
    }

    [Fact]
    public void VitalsDisplayState_AHigherOrLowerMaximum_IsNoHit()
    {
        VitalsDisplayState display = new();
        display.Reset(new VitalsRatios(1f, 1f, 1f, 1f, 1f, HpMax: 100f));

        display.Step(new VitalsRatios(100f / 120f, 1f, 1f, 1f, 1f, HpMax: 120f), 0.016f);
        display.HitAge.Should().BeGreaterThan(MeterSmoothing.HitShakeSeconds, "no point of health was lost");
        display.Step(new VitalsRatios(1f, 1f, 1f, 1f, 1f, HpMax: 80f), 0.016f);
        display.Step(new VitalsRatios(1f, 1f, 1f, 1f, 1f, HpMax: 60f), 0.016f);
        display.HitAge.Should().BeGreaterThan(MeterSmoothing.HitShakeSeconds, "the bar stayed full");
    }

    [Fact]
    public void SkillBar_ShowsOnlyTheEquippedSkillsThatAreLearned()
    {
        ushort[] known = [.. SkillBookCatalog.Embedded.All.ToArray().Take(2).Select(skill => skill.Id)];
        _session.EquippedSkills[0] = known[0];
        _session.EquippedSkills[1] = known[1];
        _session.Inner.Growth.GetSkillRank(known[1]).Returns((byte)1);
        SkillBarWidget bar = new();
        RectangleF frame = HudBarLayout.GetSkillBarFrameRect(1280, 720, 1);
        RectangleF first = HudBarLayout.GetSkillBarSlotRect(in frame, 0, 1280);

        bar.TryHitTestSkill(_session, new Vector2(first.X + 5f, first.Y + 5f), 1280, 720, out ushort skillId).Should().BeTrue();

        skillId.Should().Be(known[1], "the first equipped skill is not learned, so the second takes the first place");
    }

    [Fact]
    public void ObserveHotbar_ABagThatArrivesAgain_IsNoGain()
    {
        SlotReactions reactions = new();
        uint[] ids = new uint[9];
        int[] counts = new int[9];
        ids[0] = 7U;
        counts[0] = 5;
        Look(reactions, 0f, ids, counts);
        Look(reactions, 2f, ids, counts);

        reactions.Step(3f);
        reactions.ObserveHotbar(new uint[9], new int[9], 0, loaded: false);
        Look(reactions, 10f, ids, counts);

        reactions.TryGain(0, reduceMotion: false, out _, out _, out _).Should().BeFalse();
    }

    private static void Look(SlotReactions reactions, float time, uint[] ids, int[] counts)
    {
        reactions.Step(time);
        reactions.ObserveHotbar(ids, counts, selected: 0);
    }

    private sealed class RecordingAnswers : IChatSession
    {
        public List<(uint Notice, bool Accept)> Answered { get; } = [];

        public int WorldFeeDiamonds => 0;

        public bool TrySendCommand(string rawCommand) => true;

        public bool TrySend(ChatChannel channel, string targetName, string text) => true;

        public bool TrySetBlocked(string targetName, bool block) => true;

        public bool TryAnswer(uint noticeId, bool accept)
        {
            this.Answered.Add((noticeId, accept));
            return true;
        }

        public void DrainIncoming(List<ChatLine> output)
        {
        }
    }

    private sealed class SilentChatSession : IChatSession
    {
        public int WorldFeeDiamonds => 0;

        public bool TrySendCommand(string rawCommand) => true;

        public bool TrySend(ChatChannel channel, string targetName, string text) => true;

        public bool TrySetBlocked(string targetName, bool block) => true;

        public bool TryAnswer(uint noticeId, bool accept) => true;

        public void DrainIncoming(List<ChatLine> output)
        {
        }
    }
}
