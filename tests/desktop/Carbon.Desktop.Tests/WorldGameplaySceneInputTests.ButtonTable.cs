// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Hud.Tower;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Containers;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;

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
        /// <summary>An auctioneer in reach.</summary>
        Npc,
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
        /// <summary>The first skill slot, which opens no window.</summary>
        Skill,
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

    internal string ButtonAndRead(Over over, Holds holds, Button button)
    {
        this.Bind(holds, button);
        _scene.Settings.Display.ShowMinimap = true;
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        _session.Skills.Returns(new Abstractions.Configuration.Synced.SyncedSkillCatalog());
        _session.LocalStatusEffects.Returns(new List<LocalStatusEffect>());
        _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
        _session.Monsters.Returns(new Abstractions.Configuration.Synced.SyncedMonsterCatalog());
        _session.Races.Returns(new Abstractions.Configuration.Synced.SyncedRaceCatalog());
        this.Frame();
        if (button == Button.Held)
        {
            this.Act(By.Left, s_ground, pingHeld: false);

            // What the press opened is shut again: the rows are about the button still held.
            _scene.HudRenderer!.State.Windows.CloseAll();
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
            Holds.Skill => GameAction.Skill1,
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
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();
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
        hud["codex"] = _scene.HudRenderer!.CodexWindow.IsOpen.ToString();
        hud["inventory"] = _scene.HudRenderer!.PlayerWindow.IsOpen.ToString();
        hud["carried"] = _scene.HudRenderer!.InventoryTab.CarriedSlot.ToString(CultureInfo.InvariantCulture);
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
                     .Concat(_session.Building.ReceivedCalls())
                     .Concat(_session.Bag.ReceivedCalls())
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
                return Centre(TreasureTrackerWidget.DigRect(1280, hud.Elements.Column.TreasureTrackerTop(1280)));
            case Over.RiftRun:
                _session.Rift.View.Returns(new RiftView { Phase = RiftPhase.Run });
                this.LayOut();
                RiftView run = _session.Rift.View;
                RectangleF rift = RiftRunCardLayout.Panel(1280, in run, open: false, hud.Surface.TopStack.Instance);
                return new Vector2(rift.X + 30f, rift.Y + 16f);
            case Over.TowerRun:
                _session.Tower.View.Returns(new TowerView { Phase = TowerPhase.Fighting });
                this.LayOut();
                RectangleF tower = TowerRunWidget.Panel(1280, hud.Surface.TopStack.Instance);
                return new Vector2(tower.X + 30f, tower.Y + 16f);
            case Over.Party:
                _session.Parties.Current.Returns(new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], 1, 0));
                this.Frame();
                this.LayOut();
                return Centre(PartyFrameWidget.LeaveRect(hud.Surface.LeftColumn.Party));
            case Over.DuelBanner:
                _session.Duels.Current.Returns(new DuelView(DuelPhase.Fighting, false, 77UL, "Bo", Vector2.Zero, 200f, default, DateTimeOffset.MaxValue, null));
                this.Frame();
                this.LayOut();
                RectangleF banner = DuelBannerLayout.Banner(1280, hud.Surface.TopStack.Duel);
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
                return Centre(PlayerTargetWidget.IconRect(0, hud.Surface.LeftColumn.TargetTop));
            case Over.Window:
            case Over.BesideWindow:
                _fake.Inventory[0] = new ItemSlot(160U, 1);
                this.Press(Key.E);
                _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
                Carbon.Desktop.Hud.Common.Frames.PlayerModalLayout layout = Carbon.Desktop.Hud.Common.Frames.PlayerModalTabs.ComputeCompactLayout(1280, 720);
                return over == Over.BesideWindow ? s_beside : Centre(Carbon.Desktop.Hud.Inventory.InventoryModalLayout.GetSlotRect(in layout, 0));
            case Over.WorldMap:
                this.Press(Key.M);
                _scene.HudRenderer!.WorldMapWindow.IsOpen.Should().BeTrue();
                return new Vector2(700f, 380f);
            case Over.Npc:
                return this.Arrange(PressOn.KitOnAuction);
            default:
                throw new ArgumentOutOfRangeException(nameof(over), over, null);
        }
    }

    private void LayOut() => _scene.HudRenderer!.Stepper.Update(_fake, 1280, 720, 1f);
}
