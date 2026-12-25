// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One press has one owner: a plate takes what lands on it, and a button with an action does only that action.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(Over.Banner)]
    [InlineData(Over.Radar)]
    [InlineData(Over.Palette)]
    [InlineData(Over.Status)]
    [InlineData(Over.Hotbar)]
    [InlineData(Over.HotbarGap)]
    [InlineData(Over.SkillBar)]
    [InlineData(Over.SkillBarBorder)]
    [InlineData(Over.Chat)]
    [InlineData(Over.Treasure)]
    [InlineData(Over.RiftRun)]
    [InlineData(Over.TowerRun)]
    [InlineData(Over.Party)]
    [InlineData(Over.DuelBanner)]
    [InlineData(Over.GuildWar)]
    [InlineData(Over.Invitation)]
    [InlineData(Over.PlayerTarget)]
    public void ARightPressOnAPlate_DoesNotReachTheWorld(Over plate)
    {
        using WorldGameplaySceneInputTests rig = new(gpu: plate is >= Over.Treasure and <= Over.PlayerTarget);

        rig.ButtonAndRead(plate, Holds.Nothing, Button.Right).Should().NotContain("TryDemolishStructure");
    }

    [Fact]
    public void AnActionOnLeft_OverOpenGround_IsAllThePressDoes() =>
        this.ButtonAndRead(Over.Ground, Holds.Skill, Button.Left).Should().Be($"TryCastSkill({SkillCatalog.WhirlwindId},cursor)", "no click goes with it");

    [Fact]
    public void AnActionOnLeft_OverAnNpc_OpensNoWindow() =>
        this.ButtonAndRead(Over.Npc, Holds.Skill, Button.Left).Should().Be($"TryCastSkill({SkillCatalog.WhirlwindId},cursor)");

    [Theory]
    [InlineData(Over.Hotbar, "SelectHotbarSlot(0)")]
    [InlineData(Over.HotbarGap, "")]
    [InlineData(Over.Window, "carried=0")]
    public void AnActionOnLeft_OverAPlateOrAWindow_IsNotFired(Over over, string asked) =>
        this.ButtonAndRead(over, Holds.Skill, Button.Left).Should().Be(asked, "what is under the pointer owns the press");
}
