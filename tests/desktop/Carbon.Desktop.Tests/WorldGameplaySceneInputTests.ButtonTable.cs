// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Hud.Tower;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Containers;
using Carbon.Contracts.Social;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Whose a mouse press is: what each button asks of the session and the HUD, by what is bound to it and by what the
/// pointer is on.
/// </summary>
public sealed partial class WorldGameplaySceneInputTests
{
    /// <summary>What the pointer is on.</summary>
    public enum Over
    {
        /// <summary>Open ground.</summary>
        Ground,
        /// <summary>The navigation banner.</summary>
        Banner,
        /// <summary>The radar.</summary>
        Radar,
        /// <summary>The build palette.</summary>
        Palette,
        /// <summary>A status icon.</summary>
        Status,
        /// <summary>A hotbar slot.</summary>
        Hotbar,
        /// <summary>The hotbar's plate between two slots.</summary>
        HotbarGap,
        /// <summary>A skill slot.</summary>
        SkillBar,
        /// <summary>The border of the skill bar's plate.</summary>
        SkillBarBorder,
        /// <summary>A tab of the chat box.</summary>
        Chat,
        /// <summary>The dig button of the treasure card.</summary>
        Treasure,
        /// <summary>The body of the rift run card.</summary>
        RiftRun,
        /// <summary>The body of the tower run card.</summary>
        TowerRun,
        /// <summary>The leave button of the party frame.</summary>
        Party,
        /// <summary>The give up button of the duel banner.</summary>
        DuelBanner,
        /// <summary>The button of the guild war notice.</summary>
        GuildWar,
        /// <summary>The accept button of a trade invitation.</summary>
        Invitation,
        /// <summary>The trade button of the player target frame.</summary>
        PlayerTarget,
        /// <summary>A bag slot of the open inventory.</summary>
        Window,
        /// <summary>Beside the open inventory.</summary>
        BesideWindow,
        /// <summary>The open world map.</summary>
        WorldMap,
    }

    /// <summary>What is bound to the pressed button.</summary>
    public enum Holds
    {
        /// <summary>Attack.</summary>
        Attack,
        /// <summary>Another action: the codex.</summary>
        Codex,
        /// <summary>The ping.</summary>
        Ping,
        /// <summary>No action.</summary>
        Nothing,
    }

    /// <summary>Which button, and whether it is a press or held.</summary>
    public enum Button
    {
        /// <summary>A left press.</summary>
        Left,
        /// <summary>The left button held after a press on open ground.</summary>
        Held,
        /// <summary>A right press.</summary>
        Right,
        /// <summary>A middle press.</summary>
        Middle,
        /// <summary>A press of the first side button.</summary>
        Side,
    }

    private static readonly Vector2 s_beside = new(6f, 360f);

    /// <summary>Gets the table: place, binding, then one cell for each <see cref="Button"/>.</summary>
    public static TheoryData<Over, Holds, string, string, string, string, string> ButtonTableRows => new()
    {
        { Over.Ground, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Ground, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Ground, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Ground, Holds.Nothing, "", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Banner, Holds.Attack, "map=True", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Banner, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.Banner, Holds.Ping, "TryPing(x,y,Go) map=True", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Banner, Holds.Nothing, "map=True", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Radar, Holds.Attack, "map=True", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Radar, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.Radar, Holds.Ping, "TryPing(x,y,Go) map=True", "", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)", "TryPing(otherX,otherY,Go)" },
        { Over.Radar, Holds.Nothing, "map=True", "", "", "TryPing(otherX,otherY,Go)", "" },
        { Over.Palette, Holds.Attack, "", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Palette, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Palette, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Palette, Holds.Nothing, "", "", "", "", "" },
        { Over.Status, Holds.Attack, "", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Status, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.Status, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Status, Holds.Nothing, "", "", "", "", "" },
        { Over.Hotbar, Holds.Attack, "SelectHotbarSlot(0)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Hotbar, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Hotbar, Holds.Ping, "SelectHotbarSlot(0) TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Hotbar, Holds.Nothing, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.HotbarGap, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.HotbarGap, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.HotbarGap, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.HotbarGap, Holds.Nothing, "", "", "", "", "" },
        { Over.SkillBar, Holds.Attack, "TryCastSkill(1,elsewhere)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.SkillBar, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.SkillBar, Holds.Ping, "TryCastSkill(1,elsewhere) TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.SkillBar, Holds.Nothing, "TryCastSkill(1,elsewhere)", "", "", "", "" },
        { Over.SkillBarBorder, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.SkillBarBorder, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.SkillBarBorder, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.SkillBarBorder, Holds.Nothing, "", "", "", "", "" },
        { Over.Chat, Holds.Attack, "chat=Whisper", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Chat, Holds.Codex, "codex=True chat=Whisper", "", "codex=True", "codex=True", "codex=True" },
        { Over.Chat, Holds.Ping, "chat=Whisper", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Chat, Holds.Nothing, "chat=Whisper", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Treasure, Holds.Attack, "digs=1", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Treasure, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Treasure, Holds.Ping, "digs=1", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Treasure, Holds.Nothing, "digs=1", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.RiftRun, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.RiftRun, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.RiftRun, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.RiftRun, Holds.Nothing, "", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.TowerRun, Holds.Attack, "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.TowerRun, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.TowerRun, Holds.Ping, "TryPing(x,y,Go)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.TowerRun, Holds.Nothing, "", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Party, Holds.Attack, "toasts=1", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Party, Holds.Codex, "codex=True", "", "codex=True", "codex=True", "codex=True" },
        { Over.Party, Holds.Ping, "toasts=1", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Party, Holds.Nothing, "toasts=1", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.DuelBanner, Holds.Attack, "TrySend(Forfeit,77)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.DuelBanner, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.DuelBanner, Holds.Ping, "TrySend(Forfeit,77)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.DuelBanner, Holds.Nothing, "TrySend(Forfeit,77)", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.GuildWar, Holds.Attack, "TrySend(SignUp,)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.GuildWar, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.GuildWar, Holds.Ping, "TrySend(SignUp,)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.GuildWar, Holds.Nothing, "TrySend(SignUp,)", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Invitation, Holds.Attack, "TryRespond(77,True)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.Invitation, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.Invitation, Holds.Ping, "TryRespond(77,True)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.Invitation, Holds.Nothing, "TryRespond(77,True)", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.PlayerTarget, Holds.Attack, "TryRequest(41)", "", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)", "TryTriggerPrimaryAction(cursor)" },
        { Over.PlayerTarget, Holds.Codex, "", "", "codex=True", "codex=True", "codex=True" },
        { Over.PlayerTarget, Holds.Ping, "TryRequest(41)", "", "TryPing(x,y,Go)", "TryPing(x,y,Go)", "TryPing(x,y,Go)" },
        { Over.PlayerTarget, Holds.Nothing, "TryRequest(41)", "", "TryDemolishStructure(cursor)", "", "" },
        { Over.Window, Holds.Attack, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.Window, Holds.Codex, "codex=True inventory=False", "", "codex=True inventory=False", "codex=True inventory=False", "codex=True inventory=False" },
        { Over.Window, Holds.Ping, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.Window, Holds.Nothing, "carried=0", "", "TryQuickMoveInventorySlot(0)", "", "" },
        { Over.BesideWindow, Holds.Attack, "inventory=False", "", "", "", "" },
        { Over.BesideWindow, Holds.Codex, "inventory=False", "", "codex=True inventory=False", "codex=True inventory=False", "codex=True inventory=False" },
        { Over.BesideWindow, Holds.Ping, "inventory=False", "", "", "", "" },
        { Over.BesideWindow, Holds.Nothing, "inventory=False", "", "", "", "" },
        { Over.WorldMap, Holds.Attack, "", "", "", "", "" },
        { Over.WorldMap, Holds.Codex, "map=False codex=True", "", "map=False codex=True", "map=False codex=True", "map=False codex=True" },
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

    private string ButtonAndRead(Over over, Holds holds, Button button)
    {
        this.Bind(holds, button);
        _scene.Settings.Display.ShowMinimap = true;
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        _session.Skills.Returns(new Abstractions.Configuration.Synced.SyncedSkillCatalog());
        _session.LocalStatusEffects.Returns(new List<LocalStatusEffect>());
        _session.Monsters.Returns(new Abstractions.Configuration.Synced.SyncedMonsterCatalog());
        _session.Races.Returns(new Abstractions.Configuration.Synced.SyncedRaceCatalog());
        this.Frame();
        if (button == Button.Held)
        {
            this.Act(By.Left, s_ground, pingHeld: false);

            // What the press opened is shut again: the rows are about the button still held.
            this.Hud.CloseAllModals();
        }

        Vector2 at = this.ArrangeOver(over);
        this.ForgetCalls();
        Dictionary<string, string> before = this.ReadWholeHud();
        this.PressButton(button, at);
        return this.ReadAll(at, before);
    }

    private void Bind(Holds holds, Button button)
    {
        KeyBindings keys = _scene.Settings.Keys.Bindings;
        _ = keys.Assign(GameAction.Ping, InputBinding.Of(InputKey.Y));
        InputButton bound = button switch
        {
            Button.Right => InputButton.Right,
            Button.Middle => InputButton.Middle,
            Button.Side => InputButton.Button4,
            Button.Left or Button.Held or _ => InputButton.Left,
        };
        GameAction? action = holds switch
        {
            Holds.Attack => GameAction.Attack,
            Holds.Codex => GameAction.Codex,
            Holds.Ping => GameAction.Ping,
            Holds.Nothing or _ => null,
        };
        if (action is { } taken)
        {
            _ = keys.Assign(taken, InputBinding.Of(bound));
        }
        else if (bound == InputButton.Left)
        {
            _ = keys.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));
        }
    }

    private void PressButton(Button button, Vector2 at)
    {
        switch (button)
        {
            case Button.Left:
                this.Act(By.Left, at, pingHeld: false);
                break;
            case Button.Held:
                this.Act(By.Held, at, pingHeld: false);
                break;
            case Button.Right:
                this.Act(By.Right, at, pingHeld: false);
                break;
            case Button.Middle:
                this.Act(By.Middle, at, pingHeld: false);
                break;
            case Button.Side:
            default:
                bool[] down = new bool[8];
                down[(int)MouseButton.Button4] = true;
                _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
                this.Frame();
                break;
        }
    }

    private void ForgetCalls()
    {
        _session.ClearReceivedCalls();
        _session.Trading.ClearReceivedCalls();
        _session.Auction.ClearReceivedCalls();
        _session.Parties.ClearReceivedCalls();
        _session.Duels.ClearReceivedCalls();
        _session.GuildWars.ClearReceivedCalls();
        _session.PlayerTrade.ClearReceivedCalls();
    }

    private Dictionary<string, string> ReadWholeHud()
    {
        Dictionary<string, string> hud = this.ReadHud();
        hud["codex"] = this.Hud.ShowCodexModal.ToString();
        hud["inventory"] = this.Hud.ShowPlayerModal.ToString();
        hud["carried"] = this.Hud.CarriedInventorySlot.ToString(CultureInfo.InvariantCulture);
        hud["chat"] = this.Hud.Chat.View.Tab.ToString();
        hud["digs"] = _fake.Digs.ToString(CultureInfo.InvariantCulture);
        return hud;
    }

    private string ReadAll(Vector2 at, Dictionary<string, string> before)
    {
        Vector2 aim = _camera.ScreenToWorld(in at);
        (int tileX, int tileY) = ((int)MathF.Floor(aim.X / 32f), (int)MathF.Floor(aim.Y / 32f));
        List<string> effects = [];
        foreach (NSubstitute.Core.ICall call in _session.ReceivedCalls()
                     .Concat(_session.Trading.ReceivedCalls())
                     .Concat(_session.Auction.ReceivedCalls())
                     .Concat(_session.Parties.ReceivedCalls())
                     .Concat(_session.Duels.ReceivedCalls())
                     .Concat(_session.GuildWars.ReceivedCalls())
                     .Concat(_session.PlayerTrade.ReceivedCalls()))
        {
            string name = call.GetMethodInfo().Name;
            if ((!name.StartsWith("Try", StringComparison.Ordinal) || name.StartsWith("TryTake", StringComparison.Ordinal)) && name is not "SelectHotbarSlot" and not "SetLockedTarget")
            {
                continue;
            }

            object?[] arguments = call.GetArguments();
            System.Reflection.ParameterInfo[] parameters = call.GetMethodInfo().GetParameters();
            List<string> shown = [];
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].IsOut)
                {
                    continue;
                }

                shown.Add(arguments[i] switch
                {
                    Vector2 v => v == aim ? "cursor" : "elsewhere",
                    int n when parameters[i].Name is "tileX" => n == tileX ? "x" : "otherX",
                    int n when parameters[i].Name is "tileY" => n == tileY ? "y" : "otherY",
                    _ => Convert.ToString(arguments[i], CultureInfo.InvariantCulture) ?? "null",
                });
            }

            effects.Add($"{name}({string.Join(',', shown)})");
        }

        foreach ((string key, string value) in this.ReadWholeHud())
        {
            if (value != before[key])
            {
                effects.Add($"{key}={value}");
            }
        }

        return string.Join(' ', effects);
    }

    // Readies what the pointer is to be over and returns a point on it.
    private Vector2 ArrangeOver(Over over)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        switch (over)
        {
            case Over.Ground:
                return s_ground;
            case Over.Banner:
                return this.Arrange(PressOn.Banner);
            case Over.Radar:
                return this.Arrange(PressOn.Radar);
            case Over.Palette:
                return this.Arrange(PressOn.Palette);
            case Over.Status:
                return this.Arrange(PressOn.Status);
            case Over.Hotbar:
                return this.Arrange(PressOn.Hotbar);
            case Over.HotbarGap:
                return this.Arrange(PressOn.HotbarGap);
            case Over.SkillBar:
                return this.Arrange(PressOn.SkillBar);
            case Over.SkillBarBorder:
                return this.Arrange(PressOn.SkillBarBorder);
            case Over.Chat:
                RectangleF full = ChatPanelLayout.GetPanelRect(1280, 720);
                RectangleF box = ChatPanelLayout.GetBoxRect(in full, 0f);
                Vector2 tab = Centre(ChatPanelLayout.GetTabRect(in box, ChatTab.Whisper));
                this.Move(new Vector2(box.X + 40f, full.Bottom - 3f));
                this.Move(tab);
                return tab;
            case Over.Treasure:
                _fake.Treasure = new TreasureView(TreasureEvent.None, 1, 0, 0, 40);
                this.LayOut();
                return Centre(TreasureTrackerWidget.DigRect(1280, hud.GetTreasureTrackerTop(1280)));
            case Over.RiftRun:
                _session.Rift.Returns(new RiftView { Phase = RiftPhase.Run });
                this.LayOut();
                RectangleF rift = RiftRunWidget.Panel(1280, 0, hud.TopStack.Instance);
                return new Vector2(rift.X + 30f, rift.Y + 16f);
            case Over.TowerRun:
                _session.Tower.Returns(new TowerView { Phase = TowerPhase.Fighting });
                this.LayOut();
                RectangleF tower = TowerRunWidget.Panel(1280, hud.TopStack.Instance);
                return new Vector2(tower.X + 30f, tower.Y + 16f);
            case Over.Party:
                _session.Parties.Current.Returns(new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], 1, 0));
                this.Frame();
                this.LayOut();
                return Centre(PartyFrameWidget.LeaveRect(hud.LeftColumn.Party));
            case Over.DuelBanner:
                _session.Duels.Current.Returns(new DuelView(DuelPhase.Fighting, false, 77UL, "Bo", Vector2.Zero, 200f, default, DateTimeOffset.MaxValue, null));
                this.Frame();
                this.LayOut();
                RectangleF banner = DuelBannerLayout.Banner(1280, hud.TopStack.Duel);
                return Centre(DuelBannerLayout.GiveUp(in banner));
            case Over.GuildWar:
                GuildWarView war = new(
                    GuildWarPhase.SignUp, default, "Wolves", "WLF", false, false, default, 0, 0, 0, 0, default, default, default, 0,
                    DateTimeOffset.MaxValue, null, DateTimeOffset.MaxValue);
                _session.GuildWars.Current.Returns(war);
                this.Frame();
                this.LayOut();
                return Centre(GuildWarWidget.ButtonRect(1280, war));
            case Over.Invitation:
                List<PlayerTradeInviteView> invites = [new(77UL, "Bo", DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue)];
                _session.PlayerTrade.Invites.Returns(invites);
                this.Frame();
                this.LayOut();
                RectangleF card = InvitationLayout.Card(1280, 0);
                return Centre(InvitationLayout.Accept(in card));
            case Over.PlayerTarget:
                this.Remotes(Other(EntityId, _player + new Vector2(3000f, 0f)));
                this.Hud.FocusPlayerTarget(EntityId);
                this.Frame();
                this.LayOut();
                return Centre(PlayerTargetWidget.IconRect(0, hud.LeftColumn.TargetTop));
            case Over.Window:
            case Over.BesideWindow:
                _fake.Inventory[0] = new ItemSlot(160U, 1);
                this.Press(Key.E);
                this.Hud.ShowPlayerModal.Should().BeTrue();
                Carbon.Desktop.Hud.Character.PlayerModalLayout layout = Carbon.Desktop.Hud.Character.PlayerModalTabs.ComputeCompactLayout(1280, 720);
                return over == Over.BesideWindow ? s_beside : Centre(Carbon.Desktop.Hud.Inventory.InventoryModalLayout.GetSlotRect(in layout, 0));
            case Over.WorldMap:
                this.Press(Key.M);
                this.Hud.ShowWorldMapModal.Should().BeTrue();
                return new Vector2(700f, 380f);
            default:
                throw new ArgumentOutOfRangeException(nameof(over), over, null);
        }
    }

    private void LayOut() => _scene.HudRenderer!.Update(_fake, 1280, 720, 1f);
}
