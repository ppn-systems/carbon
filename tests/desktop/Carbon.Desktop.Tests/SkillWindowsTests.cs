// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The wall and page of the two skill windows and what a slot of the bar says (prompt 324, D8 to D16).</summary>
[Collection("GameText")]
public sealed class SkillWindowsTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly IWorldSession _world = QuietWorld.For<IWorldSession>();

    public SkillWindowsTests()
    {
        SyncedSkillCatalog skills = new();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        _world.Skills.Returns(skills);
        _world.Progression.Returns(progression);
        _world.LocalPlayerPower.Returns(ulong.MaxValue / 2);
        _world.LocalPlayerPotential.Returns(ulong.MaxValue / 2);
    }

    [Theory]
    [InlineData(false, "train")]
    [InlineData(true, "cancel skip")]
    public void TheMastersKeyboard_StopsOnlyOnTheButtonsThatAreDrawn(bool training, string expected)
    {
        this.Learned(SkillCatalog.WhirlwindId, 1);
        if (training)
        {
            _world.Growth.TrainingSkillId.Returns(SkillCatalog.WhirlwindId);
            _world.Growth.TrainingTargetRank.Returns((byte)2);
            _world.Growth.TrainingFinishUtcMs.Returns(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1_000_000L);
            _world.LocalPlayerDiamonds.Returns(1_000_000L);
        }

        HudFocusTargets targets = new();
        new SkillMasterModalWidget(_world, _world).CollectFocus(targets, _world, _world, Width, Height);

        SkillWindowLayout layout = SkillWindowLayout.For(Width, Height, strip: false);
        (string Name, RectangleF Rect)[] buttons = [("train", layout.TrainButton), ("cancel", layout.CancelButton), ("skip", layout.SkipButton)];
        List<RectangleF> stops = [.. Enumerable.Range(0, targets.Count).Select(i => targets[i])];
        string.Join(' ', buttons.Where(b => stops.Contains(b.Rect)).Select(b => b.Name)).Should().Be(expected);
        stops.Should().Contain(layout.SkillCell(passive: true, 0), "a skill not learned can be chosen, to read what it does");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TheSkillWindowsKeyboard_ReachesTheStripOnlyForASkillThatCanGoThere(int rank, bool strip)
    {
        this.Learned(SkillCatalog.WhirlwindId, (byte)rank);
        HudFocusTargets targets = new();

        new ClassSkillsModalWidget(_world, _world).CollectFocus(targets, _world, Width, Height);

        RectangleF first = SkillWindowLayout.For(Width, Height, strip: true).BarSlot(0);
        Enumerable.Range(0, targets.Count).Any(i => targets[i].Equals(first)).Should().Be(strip);
    }

    [Fact]
    public void TheStrip_NamesTheKeysOfTheBar()
    {
        ILocalizer previous = GameText.Current;
        try
        {
            Localizer localizer = EnglishText.Create();
            GameText.Current = localizer;
            SkillStripView.KeyName(0).Should().Be(GameText.CompactKeyName(GameAction.Skill1));
            KeyBindings keys = new();
            _ = keys.Assign(GameAction.Skill1, KeyBindings.Default(GameAction.Chat));

            localizer.UseKeys(keys);

            SkillStripView.KeyName(0).Should().Be(localizer.CompactKeyName(GameAction.Skill1)).And.NotBe(SkillStripView.KeyName(1));
            SkillStripView.KeyName(0).Should().NotStartWith("C+", "the key was changed from Ctrl and a number");
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    // A skill that takes 8 of 100 mana and 12 of 100 stamina.
    [Theory]
    [InlineData(0f, 0f, 100f, 100f, "Ready", 0f)]
    [InlineData(0f, 0f, 4f, 100f, "LacksMana", 0.5f)]
    [InlineData(0f, 0f, 100f, 3f, "LacksStamina", 0.25f)]
    [InlineData(0f, 0f, 4f, 9f, "LacksMana", 0.5f)]
    [InlineData(0f, 0f, 6f, 3f, "LacksStamina", 0.25f)]
    [InlineData(0f, 0.5f, 4f, 3f, "Locked", 0.5f)]
    [InlineData(6f, 0.5f, 4f, 3f, "Waiting", 0.5f)]
    public void ASlot_SaysTheOneThingThatKeepsTheSkillFromBeingCast(
        float cooldown, float lockLeft, float mana, float stamina, string state, float share)
    {
        SkillSpec spec = Skill(SkillCatalog.WhirlwindId).EvaluateRank(1) with
        {
            CooldownSeconds = 12f,
            ManaCost = 0f,
            ManaCostPercent = 0.08f,
            StaminaCost = 0f,
            StaminaCostPercent = 0.12f,
        };

        SkillSlotReading reading = SkillSlotReading.Of(in spec, cooldown, lockLeft, 1f, mana, 100f, stamina, 100f);

        reading.State.ToString().Should().Be(state);
        reading.Share.Should().BeApproximately(share, 0.001f);
        reading.Lacks.Should().Be($"{state}".StartsWith("Lacks", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(7)]
    public void ThePageOfASkill_AndItsTip_SayTheSame(int rank)
    {
        foreach (SkillDefinition skill in SkillBookCatalog.Embedded.All.ToArray())
        {
            SkillFacts page = new();
            SkillTooltipBuilder tip = new();
            byte at = (byte)Math.Min(rank, skill.MaxRank);

            _ = page.Update(skill, at, 200f, 100f);
            SkillNeed need = SkillNeed.Of(_world, skill, at);
            _ = tip.Update(skill, at, 200f, 100f, need);

            foreach (SkillFact fact in page.Lines)
            {
                tip.Lines.Should().ContainSingle(
                    line => line.Text.StartsWith(GameText.Get(fact.Label), StringComparison.Ordinal) &&
                        line.Text.Contains(fact.Now, StringComparison.Ordinal) && line.Text.EndsWith(fact.Next.Length > 0 ? fact.Next : fact.Now, StringComparison.Ordinal),
                    "{0} at rank {1}", skill.Code, at);
            }

            // The need: the page and the tip ask the same rule, and write the time with the same words.
            string[] said = [.. tip.Lines.Select(line => line.Text)];
            if (at == skill.MaxRank)
            {
                need.Next.Verdict.Should().Be(SkillRankVerdict.HighestRank);
                said.Should().Contain(GameText.Get("hud.skills.highest"), "{0}", skill.Code);
            }
            else
            {
                need.Listed.Should().BeTrue("the shipped table lists rank {0}", at + 1);
                said.Should().Contain(need.TimeLine(), "{0}", skill.Code).And.Contain(GameText.Format(
                    "hud.skills.tip_need",
                    TextArg.Compact("power", need.Next.RequiredPower),
                    TextArg.Compact("tn", need.Next.PotentialCost)));
            }
        }
    }

    [Theory]
    [InlineData(false, false, true, 1f)]
    [InlineData(true, false, false, 1f)]
    [InlineData(false, true, true, 0.35f)]
    public void ARankGained_SwellsItsPipAndRings_LessWhereAsked(bool reduceMotion, bool reduceFlashes, bool swells, float ring)
    {
        SkillDefinition[] skills = [Skill(SkillCatalog.WhirlwindId)];
        RankMoments moments = new();
        this.Learned(SkillCatalog.WhirlwindId, 1);
        moments.Observe(_world.Growth, skills, time: 1f);
        moments.RingStrength(SkillCatalog.WhirlwindId, 1f, reduceFlashes).Should().Be(0f, "a rank already there is no news");
        this.Learned(SkillCatalog.WhirlwindId, 2);

        moments.Observe(_world.Growth, skills, time: 2f);

        (moments.PipSwell(SkillCatalog.WhirlwindId, 2f, reduceMotion) > 1f).Should().Be(swells);
        moments.RingStrength(SkillCatalog.WhirlwindId, 2f, reduceFlashes).Should().BeApproximately(ring, 0.001f);
        moments.PipSwell(SkillCatalog.WhirlwindId, 3f, reduceMotion).Should().Be(1f);
        moments.RingStrength(SkillCatalog.WhirlwindId, 3f, reduceFlashes).Should().Be(0f);
    }

    [Fact]
    public void TheSkillsTab_KeepsItsPageAcrossAStall_AndOpensAnewWhenItIsMadeActive()
    {
        using WindowRecordStage stage = new();
        stage.World.Inner.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
        PlayerWindow window = stage.Hud.PlayerWindow;
        window.ActiveTab = PlayerModalTab.Skills;
        SkillWindowLayout layout = SkillWindowLayout.For(Width, Height, strip: true);
        RectangleF passive = layout.SkillCell(passive: true, 0);
        bool StripReached()
        {
            HudFocusTargets targets = new();
            stage.Hud.SkillsTab.CollectFocus(targets, Width, Height);
            return Enumerable.Range(0, targets.Count).Any(i => targets[i].Equals(layout.BarSlot(0)));
        }

        stage.Picture(stage.Hud.SkillsTab, Width, Height, null);
        HudWindowInput press = new(new Vector2(passive.X + 1f, passive.Y + 1f), Width, Height, LeftPressed: true, LeftHeld: true);
        _ = stage.Hud.SkillsTab.HandlePointer(in press);
        stage.Picture(stage.Hud.SkillsTab, Width, Height, null); // ten seconds after the last frame

        StripReached().Should().BeFalse("the page of a passive skill stays open, and it cannot go on the bar");

        window.ActiveTab = PlayerModalTab.Inventory;
        window.ActiveTab = PlayerModalTab.Skills;

        StripReached().Should().BeTrue("the tab opens on the learned skill again");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkillMomentStyle_OfSurface_ReadsSingleplayerFlag(bool singleplayer)
    {
        using WindowRecordStage stage = new();
        stage.Hud.State.IsOwnWorld = singleplayer;

        SkillMomentStyle.Of(stage.Hud.Surface, reduceMotion: false).IsOwnWorld.Should().Be(singleplayer);
    }

    private static SkillDefinition Skill(ushort id) => SkillBookCatalog.Embedded.All.ToArray().Single(s => s.Id == id);

    private void Learned(ushort skillId, byte rank) => _world.Growth.GetSkillRank(skillId).Returns(rank);
}
