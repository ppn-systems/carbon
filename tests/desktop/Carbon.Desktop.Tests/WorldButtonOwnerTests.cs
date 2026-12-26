// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;
using static Carbon.Desktop.Tests.WorldGameplaySceneInputTests;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Whose a mouse press is: a plate takes what lands on it, a button with an action does only that action, and the table
/// says what each button asks of the session and the HUD. The rig is <see cref="WorldGameplaySceneInputTests"/>.
/// </summary>
public sealed class WorldButtonOwnerTests
{
    /// <summary>Gets the table: place, binding, then one cell for each <see cref="Button"/>.</summary>
    public static TheoryData<Over, Holds, string, string, string, string, string> ButtonTableRows => new()
    {
        { Over.Ground, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Ground, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Ground, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Ground, Holds.Nothing, "", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Banner, Holds.Attack, "map=True", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Banner, Holds.Codex, "map=True", "", "", "", "codex=True" },
        { Over.Banner, Holds.Ping, "map=True", "", "", "", "TryPing(x,y,Go)" },
        { Over.Banner, Holds.Nothing, "map=True", "", "", "", "" },
        { Over.Radar, Holds.Attack, "map=True", "", "", "TryPing(otherX,otherY,Go)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Radar, Holds.Codex, "map=True", "", "", "TryPing(otherX,otherY,Go)", "codex=True" },
        { Over.Radar, Holds.Ping, "TryPing(otherX,otherY,Go)", "", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)" },
        { Over.Radar, Holds.Nothing, "map=True", "", "", "TryPing(otherX,otherY,Go)", "" },
        { Over.Palette, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Palette, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.Palette, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.Palette, Holds.Nothing, "", "", "", "", "" },
        { Over.Status, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Status, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.Status, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.Status, Holds.Nothing, "", "", "", "", "" },
        { Over.Hotbar, Holds.Attack, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Hotbar, Holds.Codex, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "codex=True" },
        { Over.Hotbar, Holds.Ping, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "TryPing(x,y,Go)" },
        { Over.Hotbar, Holds.Nothing, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.HotbarGap, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.HotbarGap, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.HotbarGap, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.HotbarGap, Holds.Nothing, "", "", "", "", "" },
        { Over.SkillBar, Holds.Attack, "TryCastSkill(1,elsewhere)", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.SkillBar, Holds.Codex, "TryCastSkill(1,elsewhere)", "", "", "", "codex=True" },
        { Over.SkillBar, Holds.Ping, "TryCastSkill(1,elsewhere)", "", "", "", "TryPing(x,y,Go)" },
        { Over.SkillBar, Holds.Nothing, "TryCastSkill(1,elsewhere)", "", "", "", "" },
        { Over.SkillBarBorder, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.SkillBarBorder, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.SkillBarBorder, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.SkillBarBorder, Holds.Nothing, "", "", "", "", "" },
        { Over.Chat, Holds.Attack, "chat=Whisper", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Chat, Holds.Codex, "chat=Whisper", "", "", "", "codex=True" },
        { Over.Chat, Holds.Ping, "chat=Whisper", "", "", "", "TryPing(x,y,Go)" },
        { Over.Chat, Holds.Nothing, "chat=Whisper", "", "", "", "" },
        { Over.Treasure, Holds.Attack, "digs=1", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Treasure, Holds.Codex, "digs=1", "", "", "", "codex=True" },
        { Over.Treasure, Holds.Ping, "digs=1", "", "", "", "TryPing(x,y,Go)" },
        { Over.Treasure, Holds.Nothing, "digs=1", "", "", "", "" },
        { Over.RiftRun, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.RiftRun, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.RiftRun, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.RiftRun, Holds.Nothing, "", "", "", "", "" },
        { Over.TowerRun, Holds.Attack, "", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.TowerRun, Holds.Codex, "", "", "", "", "codex=True" },
        { Over.TowerRun, Holds.Ping, "", "", "", "", "TryPing(x,y,Go)" },
        { Over.TowerRun, Holds.Nothing, "", "", "", "", "" },
        { Over.Party, Holds.Attack, "toasts=1", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Party, Holds.Codex, "toasts=1", "", "", "", "codex=True" },
        { Over.Party, Holds.Ping, "toasts=1", "", "", "", "TryPing(x,y,Go)" },
        { Over.Party, Holds.Nothing, "toasts=1", "", "", "", "" },
        { Over.DuelBanner, Holds.Attack, "TrySend(Forfeit,77)", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.DuelBanner, Holds.Codex, "TrySend(Forfeit,77)", "", "", "", "codex=True" },
        { Over.DuelBanner, Holds.Ping, "TrySend(Forfeit,77)", "", "", "", "TryPing(x,y,Go)" },
        { Over.DuelBanner, Holds.Nothing, "TrySend(Forfeit,77)", "", "", "", "" },
        { Over.GuildWar, Holds.Attack, "TrySend(SignUp,)", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.GuildWar, Holds.Codex, "TrySend(SignUp,)", "", "", "", "codex=True" },
        { Over.GuildWar, Holds.Ping, "TrySend(SignUp,)", "", "", "", "TryPing(x,y,Go)" },
        { Over.GuildWar, Holds.Nothing, "TrySend(SignUp,)", "", "", "", "" },
        { Over.Invitation, Holds.Attack, "TryRespond(77,True)", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.Invitation, Holds.Codex, "TryRespond(77,True)", "", "", "", "codex=True" },
        { Over.Invitation, Holds.Ping, "TryRespond(77,True)", "", "", "", "TryPing(x,y,Go)" },
        { Over.Invitation, Holds.Nothing, "TryRespond(77,True)", "", "", "", "" },
        { Over.PlayerTarget, Holds.Attack, "TryRequest(41)", "", "", "", "TryTriggerPrimaryAction(cursor)" },
        { Over.PlayerTarget, Holds.Codex, "TryRequest(41)", "", "", "", "codex=True" },
        { Over.PlayerTarget, Holds.Ping, "TryRequest(41)", "", "", "", "TryPing(x,y,Go)" },
        { Over.PlayerTarget, Holds.Nothing, "TryRequest(41)", "", "", "", "" },
        { Over.Window, Holds.Attack, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.Window, Holds.Codex, "carried=0", "", "TryQuickMoveInventorySlot(0)", "codex=True inventory=False", "codex=True inventory=False" },
        { Over.Window, Holds.Ping, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.Window, Holds.Nothing, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.BesideWindow, Holds.Attack, "inventory=False", "", "", "", "" },
        { Over.BesideWindow, Holds.Codex, "codex=True inventory=False", "", "codex=True inventory=False", "codex=True inventory=False", "codex=True inventory=False" },
        { Over.BesideWindow, Holds.Ping, "", "", "", "", "" },
        { Over.BesideWindow, Holds.Nothing, "inventory=False", "", "", "", "" },
        { Over.WorldMap, Holds.Attack, "", "", "", "TryPing(otherX,otherY,Go)", "" },
        { Over.WorldMap, Holds.Codex, "", "", "", "TryPing(otherX,otherY,Go)", "map=False codex=True" },
        { Over.WorldMap, Holds.Ping, "TryPing(otherX,otherY,Go)", "", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)" },
        { Over.WorldMap, Holds.Nothing, "", "", "", "TryPing(otherX,otherY,Go)", "" },
    };

    [Theory]
    [MemberData(nameof(ButtonTableRows))]
    public void AButton_GoesToWhoeverOwnsIt(Over over, Holds holds, string left, string held, string right, string middle, string side)
    {
        string[] cells = [left, held, right, middle, side];
        foreach (Button button in Enum.GetValues<Button>())
        {
            using WorldGameplaySceneInputTests rig = new(gpu: over is >= Over.Treasure and <= Over.PlayerTarget);
            rig.ButtonAndRead(over, holds, button).Should().Be(cells[(int)button], $"{button} holding {holds} over {over}");
        }
    }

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
    public void AnActionOnLeft_OverOpenGround_IsAllThePressDoes()
    {
        using WorldGameplaySceneInputTests rig = new();

        rig.ButtonAndRead(Over.Ground, Holds.Skill, Button.Left).Should().Be($"TryCastSkill({SkillCatalog.WhirlwindId},cursor)", "no click goes with it");
    }

    [Fact]
    public void AnActionOnLeft_OverAnNpc_OpensNoWindow()
    {
        using WorldGameplaySceneInputTests rig = new();

        rig.ButtonAndRead(Over.Npc, Holds.Skill, Button.Left).Should().Be($"TryCastSkill({SkillCatalog.WhirlwindId},cursor)");
    }

    [Theory]
    [InlineData(Over.Hotbar, "SelectHotbarSlot(0)")]
    [InlineData(Over.HotbarGap, "")]
    [InlineData(Over.Window, "carried=0")]
    public void AnActionOnLeft_OverAPlateOrAWindow_IsNotFired(Over over, string asked)
    {
        using WorldGameplaySceneInputTests rig = new();

        rig.ButtonAndRead(over, Holds.Skill, Button.Left).Should().Be(asked, "what is under the pointer owns the press");
    }
}
