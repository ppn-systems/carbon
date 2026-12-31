// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Actors;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a press asks of the session and the HUD, state by button, over whole scene frames. Each cell lists the requests
/// sent and what changed on the HUD, in the frame of the press.
/// </summary>
public sealed partial class WorldGameplaySceneInputTests
{
    private const ushort NpcArchetype = 900;
    private const ulong EntityId = 41UL;

    /// <summary>What the press lands on, or what is in hand.</summary>
    public enum PressOn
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
        /// <summary>A skill slot.</summary>
        SkillBar,
        /// <summary>Open ground with the ping key held.</summary>
        PingHeld,
        /// <summary>A single-tile blueprint.</summary>
        PlaceOne,
        /// <summary>A line blueprint.</summary>
        PlaceLine,
        /// <summary>The demolish order.</summary>
        Demolish,
        /// <summary>The repair order.</summary>
        Repair,
        /// <summary>The uninstall order.</summary>
        Uninstall,
        /// <summary>The roof order.</summary>
        NoRoof,
        /// <summary>A build hammer in hand.</summary>
        Hammer,
        /// <summary>A kit in hand.</summary>
        Kit,
        /// <summary>A turned kit in hand.</summary>
        KitTurned,
        /// <summary>A kit in hand in creative mode.</summary>
        KitCreative,
        /// <summary>A turned kit in hand in creative mode.</summary>
        KitTurnedCreative,
        /// <summary>A rod in hand.</summary>
        Rod,
        /// <summary>A potion in hand.</summary>
        Potion,
        /// <summary>Creative mode, a wall under the cursor.</summary>
        CreativeWall,
        /// <summary>Creative mode, a wall under a hotbar slot.</summary>
        CreativeWallUnderHud,
        /// <summary>The demolish order, the pointer on a status icon.</summary>
        ToolOverStatus,
        /// <summary>A build hammer in hand, the pointer on a skill slot.</summary>
        HammerOverSkillBar,
        /// <summary>A blueprint with the ping key held.</summary>
        PingHeldPlacing,
        /// <summary>A hotbar slot with the ping key held.</summary>
        PingHeldOverHotbar,
        /// <summary>A blueprint, the pointer on a hotbar slot.</summary>
        PlaceOverHotbar,
        /// <summary>The demolish order, the pointer on a hotbar slot.</summary>
        ToolOverHotbar,
        /// <summary>The demolish order with a hammer in hand.</summary>
        ToolWithHammer,
        /// <summary>The demolish order, a trader under the cursor.</summary>
        ToolOnTrader,
        /// <summary>A hammer in hand, a monster under the cursor.</summary>
        HammerOnMonster,
        /// <summary>A hammer in hand, a trader under the cursor.</summary>
        HammerOnTrader,
        /// <summary>A kit in hand, a player under the cursor.</summary>
        KitOnPlayer,
        /// <summary>A kit in hand, an auctioneer under the cursor.</summary>
        KitOnAuction,
        /// <summary>The ping bound to the middle button, the pointer on the radar.</summary>
        PingButtonOnRadar,
        /// <summary>Creative mode, a wall under the radar.</summary>
        CreativeOnRadar,
        /// <summary>The HUD hidden, the pointer where the hotbar was.</summary>
        HiddenHud,
        /// <summary>An auctioneer that answers.</summary>
        Auction,
        /// <summary>An auctioneer that refuses.</summary>
        AuctionRefused,
        /// <summary>A fortune teller in reach.</summary>
        Wheel,
        /// <summary>A fortune teller out of reach.</summary>
        WheelFar,
        /// <summary>A quest giver in reach.</summary>
        Quest,
        /// <summary>A quest giver out of reach.</summary>
        QuestFar,
        /// <summary>A festival keeper in reach.</summary>
        Festival,
        /// <summary>A festival keeper out of reach.</summary>
        FestivalFar,
        /// <summary>A rift keeper in reach.</summary>
        Rift,
        /// <summary>A rift keeper out of reach.</summary>
        RiftFar,
        /// <summary>A tower keeper in reach.</summary>
        Tower,
        /// <summary>A tower keeper out of reach.</summary>
        TowerFar,
        /// <summary>A forge artisan by its forge.</summary>
        Forge,
        /// <summary>A forge artisan with no forge in reach.</summary>
        ForgeRefused,
        /// <summary>A trader that opens.</summary>
        Trader,
        /// <summary>A trader that refuses.</summary>
        TraderRefused,
        /// <summary>A trading smith whose trade refuses, by its forge.</summary>
        TradingSmithRefused,
        /// <summary>A trading smith who is a talk goal.</summary>
        TalkGoalTrader,
        /// <summary>A trading smith who is a talk goal, beyond the reach of a click.</summary>
        TalkGoalTraderFar,
        /// <summary>An auctioneer who is a talk goal.</summary>
        TalkGoalAuction,
        /// <summary>A talk goal who trades nothing.</summary>
        TalkGoal,
        /// <summary>Another player.</summary>
        Player,
        /// <summary>The duel opponent.</summary>
        Opponent,
        /// <summary>A monster.</summary>
        Monster,
        /// <summary>A monster before a player in the list.</summary>
        MonsterThenPlayer,
        /// <summary>A player before a monster in the list.</summary>
        PlayerThenMonster,
        /// <summary>A monster before an auctioneer in the list.</summary>
        MonsterThenAuction,
        /// <summary>A hotbar slot while status details are open.</summary>
        StatusOpenOverHotbar,
        /// <summary>A palette order while status details are open.</summary>
        StatusOpenOverPalette,
        /// <summary>A skill slot with the ping key held.</summary>
        PingHeldOverSkillBar,
        /// <summary>The demolish order, a trading talk goal under the cursor.</summary>
        ToolOnTalkGoal,
        /// <summary>Creative mode, a wall under the cursor, the ping bound to the middle button.</summary>
        PingButtonOnWall,
        /// <summary>Creative mode, a wall under the hotbar's plate between two slots.</summary>
        HotbarGap,
        /// <summary>Creative mode, a wall under the border of the skill bar's plate.</summary>
        SkillBarBorder,
    }

    /// <summary>How the button acts.</summary>
    public enum By
    {
        /// <summary>A left press.</summary>
        Left,
        /// <summary>The left button held after a press that struck.</summary>
        Held,
        /// <summary>A right press.</summary>
        Right,
        /// <summary>A middle press.</summary>
        Middle,
        /// <summary>An attack bound to a key.</summary>
        AttackKey,
        /// <summary>A right press while the left button is held after a press that struck.</summary>
        RightWhileHeld,
    }

    private const string Strike = "TryTriggerPrimaryAction(cursor)";
    private const string Demolish = "TryDemolishStructure(cursor)";
    private const string StrikeAndDemolish = Strike + " " + Demolish;

    /// <summary>Gets the table: state, then one cell for each <see cref="By"/>.</summary>
    public static TheoryData<PressOn, string, string, string, string, string, string> PressTableRows => new()
    {
        { PressOn.Ground, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Banner, "map=True", "", "", "", Strike, "" },
        { PressOn.Radar, "map=True", "", "", "TryPing(otherX,otherY,Go)", Strike, "" },
        { PressOn.Palette, "", "", "", "", Strike, "" },
        { PressOn.Status, "", "", "", "", Strike, "" },
        { PressOn.Hotbar, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", Strike, "TryQuickMoveInventorySlot(0)" },
        { PressOn.SkillBar, "TryCastSkill(1,elsewhere)", "", "", "", Strike, "" },
        { PressOn.PingHeld, "TryPing(x,y,Go)", "", Demolish, "", Strike, Demolish },
        { PressOn.PlaceOne, "TryPlaceStructure(x,y,WoodWall,North)", "", "tool=None", "", "", "tool=None" },
        { PressOn.PlaceLine, "drag=True", "", "tool=None", "", "", "tool=None" },
        { PressOn.Demolish, Demolish, "", "tool=None", "", "", "tool=None" },
        { PressOn.Repair, "TryRepairStructure(x,y)", "", "tool=None", "", "", "tool=None" },
        { PressOn.Uninstall, "TryUninstallStructure(x,y)", "", "tool=None", "", "", "tool=None" },
        { PressOn.NoRoof, "TryToggleNoRoof(x,y,True)", "", "tool=None", "", "", "tool=None" },
        { PressOn.Hammer, "palette=True", Strike, "palette=True", "", Strike, "TryTriggerPrimaryAction(cursor) palette=True" },
        { PressOn.Kit, "TryPlaceStructure(x,y,PeachBlossom,North)", "", Demolish, "", Strike, Demolish },
        { PressOn.KitTurned, "TryPlaceStructure(x,y,PeachBlossom,East)", "", Demolish, "", Strike, Demolish },
        { PressOn.KitCreative, Strike, "", Demolish, "", Strike, Demolish },
        { PressOn.KitTurnedCreative, "TryPlaceStructure(x,y,PeachBlossom,East)", "", Demolish, "", Strike, Demolish },
        { PressOn.Rod, Strike, "", Demolish, "", Strike, Demolish },
        { PressOn.Potion, "toasts=1", "", Demolish, "", "toasts=1", Demolish },
        { PressOn.CreativeWall, Strike, Strike, Demolish, "palette=True tool=Place", Strike, StrikeAndDemolish },
        { PressOn.CreativeWallUnderHud, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", Strike, "TryQuickMoveInventorySlot(0)" },
        { PressOn.ToolOverStatus, "", "", "tool=None", "", "", "tool=None" },
        { PressOn.HammerOverSkillBar, "TryCastSkill(1,elsewhere)", "", "", "", Strike, "" },
        { PressOn.HiddenHud, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Auction, "TryOpen()", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.AuctionRefused, "TryTriggerPrimaryAction(cursor) TryOpen()", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Wheel, "wheel=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.WheelFar, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Quest, "quests=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.QuestFar, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Festival, "festival=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.FestivalFar, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Rift, "Rift.TryView(41) rift=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.RiftFar, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Tower, "Tower.TryView(41) tower=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TowerFar, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Forge, "forge=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.ForgeRefused, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Trader, "TryOpen(41)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TraderRefused, "TryTriggerPrimaryAction(cursor) TryOpen(41)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TradingSmithRefused, "TryOpen(41) forge=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TalkGoalTrader, "quests=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TalkGoalTraderFar, "TryOpen(41)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TalkGoalAuction, "quests=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.TalkGoal, "quests=True", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Player, "targets=41", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Opponent, Strike, Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.Monster, "SetLockedTarget(41) TryTriggerPrimaryAction(cursor)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.MonsterThenPlayer, "SetLockedTarget(41) TryTriggerPrimaryAction(cursor)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.PlayerThenMonster, "targets=42", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.MonsterThenAuction, "SetLockedTarget(42) TryTriggerPrimaryAction(cursor)", Strike, Demolish, "", Strike, StrikeAndDemolish },
        { PressOn.PingHeldPlacing, "TryPing(x,y,Go)", "", "tool=None", "", "", "tool=None" },
        { PressOn.PingHeldOverHotbar, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", Strike, "TryQuickMoveInventorySlot(0)" },
        { PressOn.PlaceOverHotbar, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "", "TryQuickMoveInventorySlot(0)" },
        { PressOn.ToolOverHotbar, "SelectHotbarSlot(0)", "", "TryQuickMoveInventorySlot(0)", "", "", "TryQuickMoveInventorySlot(0)" },
        { PressOn.ToolWithHammer, Demolish, "", "tool=None", "", "", "tool=None" },
        { PressOn.ToolOnTrader, Demolish, "", "tool=None", "", "", "tool=None" },
        { PressOn.HammerOnMonster, "SetLockedTarget(41) palette=True", Strike, "palette=True", "", Strike, "TryTriggerPrimaryAction(cursor) palette=True" },
        { PressOn.HammerOnTrader, "TryOpen(41)", Strike, "palette=True", "", Strike, "TryTriggerPrimaryAction(cursor) palette=True" },
        { PressOn.KitOnPlayer, "targets=41", "", Demolish, "", Strike, Demolish },
        { PressOn.KitOnAuction, "TryOpen()", "", Demolish, "", Strike, Demolish },
        { PressOn.PingButtonOnRadar, "map=True", "", "", "TryPing(otherX,otherY,Go)", Strike, "" },
        { PressOn.CreativeOnRadar, "map=True", "", "", "TryPing(otherX,otherY,Go)", Strike, "" },
        { PressOn.StatusOpenOverHotbar, "", "", "TryQuickMoveInventorySlot(0)", "", Strike, "TryQuickMoveInventorySlot(0)" },
        { PressOn.StatusOpenOverPalette, "tool=Demolish", "", "", "", Strike, "" },
        { PressOn.PingHeldOverSkillBar, "TryCastSkill(1,elsewhere)", "", "", "", Strike, "" },
        { PressOn.ToolOnTalkGoal, Demolish, "", "tool=None", "", "", "tool=None" },
        { PressOn.PingButtonOnWall, Strike, Strike, Demolish, "TryPing(x,y,Go)", Strike, StrikeAndDemolish },
        { PressOn.HotbarGap, "", "", "", "", Strike, "" },
        { PressOn.SkillBarBorder, "", "", "", "", Strike, "" },
    };

    [Theory]
    [MemberData(nameof(PressTableRows))]
    public void APress_AsksWhatTheTableSays(PressOn state, string left, string held, string right, string middle, string attackKey, string rightWhileHeld)
    {
        string[] cells = [left, held, right, middle, attackKey, rightWhileHeld];
        foreach (By by in Enum.GetValues<By>())
        {
            using WorldGameplaySceneInputTests rig = new();
            rig.PressAndRead(state, by).Should().Be(cells[(int)by], $"{by} on {state}");
        }
    }

    private string PressAndRead(PressOn state, By by)
    {
        if (by == By.AttackKey)
        {
            _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));
        }

        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Ping, InputBinding.Of(InputKey.Y));
        _scene.Settings.Display.ShowMinimap = true;
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        _session.Skills.Returns(new Abstractions.Configuration.Synced.SyncedSkillCatalog());
        _session.LocalStatusEffects.Returns(new List<LocalStatusEffect>());
        this.Frame();
        if (by is By.Held or By.RightWhileHeld)
        {
            this.Hold(s_ground, wasDown: false);
        }

        Vector2 at = this.Arrange(state);
        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();
        _session.Trading.ClearReceivedCalls();
        _session.Auction.ClearReceivedCalls();
        _session.Parties.ClearReceivedCalls();
        _session.Rift.ClearReceivedCalls();
        _session.Tower.ClearReceivedCalls();
        _session.Travel.ClearReceivedCalls();
        _session.Forge.ClearReceivedCalls();
        _session.Farming.ClearReceivedCalls();
        _session.LuckyWheel.ClearReceivedCalls();
        _session.Death.ClearReceivedCalls();
        Dictionary<string, string> before = this.ReadHud();
        this.Act(by, at, state is PressOn.PingHeld or PressOn.PingHeldPlacing or PressOn.PingHeldOverHotbar or PressOn.PingHeldOverSkillBar);
        return this.Read(at, before);
    }

    private void Act(By by, Vector2 at, bool pingHeld)
    {
        bool[] down = new bool[8];
        bool[] previous = new bool[8];
        bool[] keys = new bool[512];
        bool[] keysBefore = new bool[512];
        if (pingHeld)
        {
            keys[(int)Key.Y] = true;
            keysBefore[(int)Key.Y] = true;
        }

        switch (by)
        {
            case By.Left:
                down[(int)MouseButton.Left] = true;
                break;
            case By.Held:
                down[(int)MouseButton.Left] = true;
                previous[(int)MouseButton.Left] = true;
                break;
            case By.RightWhileHeld:
                down[(int)MouseButton.Left] = true;
                previous[(int)MouseButton.Left] = true;
                down[(int)MouseButton.Right] = true;
                break;
            case By.Right:
                down[(int)MouseButton.Right] = true;
                break;
            case By.Middle:
                down[(int)MouseButton.Middle] = true;
                break;
            case By.AttackKey:
            default:
                keys[(int)Key.H] = true;
                break;
        }

        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, previous);
        _keyboard = new KeyboardSnapshot(keys, keysBefore);
        this.Frame();
    }

    private Dictionary<string, string> ReadHud()
    {
        BuildPaletteState palette = this.Hud.BuildPalette;
        return new Dictionary<string, string>
        {
            ["map"] = _scene.HudRenderer!.WorldMapWindow.IsOpen.ToString(),
            ["palette"] = palette.IsOpen.ToString(),
            ["tool"] = palette.ToolMode.ToString(),
            ["drag"] = palette.IsDragging.ToString(),
            ["quests"] = _scene.HudRenderer!.QuestWindow.IsOpen.ToString(),
            ["festival"] = _scene.HudRenderer!.FestivalWindow.IsOpen.ToString(),
            ["rift"] = _scene.HudRenderer!.RiftWindow.IsOpen.ToString(),
            ["tower"] = _scene.HudRenderer!.TowerWindow.IsOpen.ToString(),
            ["wheel"] = _scene.HudRenderer!.LuckyWheelWindow.IsOpen.ToString(),
            ["forge"] = _scene.HudRenderer!.ForgeWindow.IsOpen.ToString(),
            ["targets"] = string.Join('+', this.Hud.PlayerTargets),
            ["toasts"] = _scene.HudRenderer!.Toasts.Count.ToString(CultureInfo.InvariantCulture),
        };
    }

    private string Read(Vector2 at, Dictionary<string, string> before)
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
                     .Concat(_session.Rift.ReceivedCalls())
                     .Concat(_session.Tower.ReceivedCalls())
                     .Concat(_session.Travel.ReceivedCalls())
                     .Concat(_session.Forge.ReceivedCalls())
                     .Concat(_session.Farming.ReceivedCalls())
                     .Concat(_session.LuckyWheel.ReceivedCalls())
                     .Concat(_session.Death.ReceivedCalls()))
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

            // Two features name their command alike, so the feature asked stands in front.
            Type? feature = call.GetMethodInfo().DeclaringType;
            string owner = feature == typeof(Abstractions.World.Activities.Runs.IRiftSession) ? "Rift."
                : feature == typeof(Abstractions.World.Activities.Runs.ITowerSession) ? "Tower."
                : string.Empty;
            effects.Add($"{owner}{name}({string.Join(',', shown)})");
        }

        foreach ((string key, string value) in this.ReadHud())
        {
            if (value != before[key])
            {
                effects.Add($"{key}={value}");
            }
        }

        return string.Join(' ', effects);
    }

    // Readies the state without running a frame (a frame would end a held press) and returns where the press lands.
    private Vector2 Arrange(PressOn state)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        BuildPaletteState palette = this.Hud.BuildPalette;
        Vector2 aim = _camera.ScreenToWorld(in s_ground);
        switch (state)
        {
            case PressOn.Ground:
            case PressOn.PingHeld:
                return s_ground;
            case PressOn.Banner:
                hud.Map.Exploration.Map.Way.RecordDeath(_player + new Vector2(900f, 0f), 32f);
                hud.Map.Exploration.Map.Way.TrackDeath(true);
                return this.FindPoint(this.BannerAt);
            case PressOn.Radar:
                return this.FindPoint(p => hud.Elements.Minimap.TryHitTestMinimap(p, 1280));
            case PressOn.Palette:
                palette.IsOpen = true;
                return this.FindPoint(p => hud.Elements.BuildPalette.IsOverBuildPalette(p, 1280, 720));
            case PressOn.Status:
                _session.LocalStatusEffects.Returns(new List<LocalStatusEffect> { new(1, 1, 30f, 60f, 1f, 0, 0) });
                return this.FindPoint(p => hud.Elements.StatusStrip.IsOverStatusStrip(_fake, p, 1280));
            case PressOn.Hotbar:
                return this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressOn.SkillBar:
                _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
                _session.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
                return this.FindPoint(p => hud.Elements.SkillBar.TryHitTestSkill(_fake, p, 1280, 720, out _));
            case PressOn.PlaceOne:
            case PressOn.PlaceLine:
                palette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
                palette.DrawMode = state == PressOn.PlaceOne ? BuildDrawMode.SingleTile : BuildDrawMode.Line;
                return s_ground;
            case PressOn.Demolish:
                palette.SelectOrderTool(BuildToolMode.Demolish);
                return s_ground;
            case PressOn.Repair:
                palette.SelectOrderTool(BuildToolMode.Repair);
                return s_ground;
            case PressOn.Uninstall:
                palette.SelectOrderTool(BuildToolMode.Uninstall);
                return s_ground;
            case PressOn.NoRoof:
                palette.SelectOrderTool(BuildToolMode.NoRoof);
                return s_ground;
            case PressOn.Hammer:
                _fake.Inventory[0] = new ItemSlot(219U, 1);
                return s_ground;
            case PressOn.Kit:
            case PressOn.KitTurned:
            case PressOn.KitCreative:
            case PressOn.KitTurnedCreative:
                _fake.Inventory[0] = new ItemSlot(465U, 1);
                _session.IsLocalPlayerCreative.Returns(state is PressOn.KitCreative or PressOn.KitTurnedCreative);
                if (state is PressOn.KitTurned or PressOn.KitTurnedCreative)
                {
                    palette.RotateClockwise();
                }

                return s_ground;
            case PressOn.Rod:
                _fake.Inventory[0] = new ItemSlot(371U, 1);
                return s_ground;
            case PressOn.Potion:
                _fake.Inventory[0] = new ItemSlot(160U, 1);
                return s_ground;
            case PressOn.CreativeWall:
                _session.IsLocalPlayerCreative.Returns(true);
                this.Wall(aim);
                return s_ground;
            case PressOn.CreativeWallUnderHud:
                _session.IsLocalPlayerCreative.Returns(true);
                Vector2 over = this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
                this.Wall(_camera.ScreenToWorld(in over));
                return over;
            case PressOn.ToolOverStatus:
                palette.SelectOrderTool(BuildToolMode.Demolish);
                _session.LocalStatusEffects.Returns(new List<LocalStatusEffect> { new(1, 1, 30f, 60f, 1f, 0, 0) });
                return this.FindPoint(p => hud.Elements.StatusStrip.IsOverStatusStrip(_fake, p, 1280));
            case PressOn.HammerOverSkillBar:
                _fake.Inventory[0] = new ItemSlot(219U, 1);
                _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
                _session.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
                return this.FindPoint(p => hud.Elements.SkillBar.TryHitTestSkill(_fake, p, 1280, 720, out _));
            case PressOn.PingHeldPlacing:
                palette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
                palette.DrawMode = BuildDrawMode.SingleTile;
                return s_ground;
            case PressOn.PingHeldOverHotbar:
                return this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressOn.PlaceOverHotbar:
                palette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
                palette.IsOpen = false;
                return this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressOn.ToolOverHotbar:
                palette.SelectOrderTool(BuildToolMode.Demolish);
                return this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressOn.ToolWithHammer:
                _fake.Inventory[0] = new ItemSlot(219U, 1);
                palette.SelectOrderTool(BuildToolMode.Demolish);
                return s_ground;
            case PressOn.ToolOnTrader:
                palette.SelectOrderTool(BuildToolMode.Demolish);
                _session.Trading.TryOpen(EntityId).Returns(true);
                return this.Stand(NpcCapabilities.Trader, far: false);
            case PressOn.HammerOnMonster:
                _fake.Inventory[0] = new ItemSlot(219U, 1);
                this.Remotes(Monster(EntityId, aim));
                return s_ground;
            case PressOn.HammerOnTrader:
                _fake.Inventory[0] = new ItemSlot(219U, 1);
                _session.Trading.TryOpen(EntityId).Returns(true);
                return this.Stand(NpcCapabilities.Trader, far: false);
            case PressOn.KitOnPlayer:
                _fake.Inventory[0] = new ItemSlot(465U, 1);
                this.Remotes(Other(EntityId, aim));
                return s_ground;
            case PressOn.KitOnAuction:
                _fake.Inventory[0] = new ItemSlot(465U, 1);
                _session.Auction.TryOpen().Returns(true);
                return this.Stand(NpcCapabilities.Auction, far: false);
            case PressOn.PingButtonOnRadar:
                _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Ping, InputBinding.Of(InputButton.Middle));
                return this.FindPoint(p => hud.Elements.Minimap.TryHitTestMinimap(p, 1280));
            case PressOn.CreativeOnRadar:
                _session.IsLocalPlayerCreative.Returns(true);
                Vector2 radar = this.FindPoint(p => hud.Elements.Minimap.TryHitTestMinimap(p, 1280));
                this.Wall(_camera.ScreenToWorld(in radar));
                return radar;
            case PressOn.StatusOpenOverHotbar:
                this.OpenStatusDetails();
                return this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
            case PressOn.StatusOpenOverPalette:
                this.OpenStatusDetails();
                palette.IsOpen = true;
                return this.FindPoint(this.DemolishOrderAt);
            case PressOn.PingHeldOverSkillBar:
                _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
                _session.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
                return this.FindPoint(p => hud.Elements.SkillBar.TryHitTestSkill(_fake, p, 1280, 720, out _));
            case PressOn.ToolOnTalkGoal:
                palette.SelectOrderTool(BuildToolMode.Demolish);
                _fake.TalkGoals.Add(NpcArchetype);
                return this.Stand(NpcCapabilities.Trader, far: false);
            case PressOn.PingButtonOnWall:
                _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Ping, InputBinding.Of(InputButton.Middle));
                _session.IsLocalPlayerCreative.Returns(true);
                this.Wall(aim);
                return s_ground;
            case PressOn.HotbarGap:
                _session.IsLocalPlayerCreative.Returns(true);
                Vector2 gap = this.FindPoint(p => this.IsBetweenSlots(p + new Vector2(2f, 2f)));
                this.Wall(_camera.ScreenToWorld(in gap));
                return gap;
            case PressOn.SkillBarBorder:
                _session.IsLocalPlayerCreative.Returns(true);
                _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
                _session.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
                Vector2 border = this.FindPoint(p => this.IsOnSkillBarBorder(p + new Vector2(2f, 2f)));
                this.Wall(_camera.ScreenToWorld(in border));
                return border;
            case PressOn.HiddenHud:
                Vector2 slot = this.FindPoint(p => hud.Elements.Hotbar.TryHitTestHotbar(p, 1280, 720, out _));
                this.Hud.IsVisible = false;
                return slot;
            case PressOn.Auction:
            case PressOn.AuctionRefused:
                _session.Auction.TryOpen().Returns(state == PressOn.Auction);
                return this.Stand(NpcCapabilities.Auction, far: false);
            case PressOn.Wheel:
            case PressOn.WheelFar:
                return this.Stand(NpcCapabilities.LuckyWheel, state == PressOn.WheelFar);
            case PressOn.Quest:
            case PressOn.QuestFar:
                return this.Stand(NpcCapabilities.Quest, state == PressOn.QuestFar);
            case PressOn.Festival:
            case PressOn.FestivalFar:
                return this.Stand(NpcCapabilities.Festival, state == PressOn.FestivalFar);
            case PressOn.Rift:
            case PressOn.RiftFar:
                return this.Stand(NpcCapabilities.Rift, state == PressOn.RiftFar);
            case PressOn.Tower:
            case PressOn.TowerFar:
                return this.Stand(NpcCapabilities.Tower, state == PressOn.TowerFar);
            case PressOn.Forge:
            case PressOn.ForgeRefused:
                _session.IsNearForgeStation(Arg.Any<float>()).Returns(state == PressOn.Forge);
                return this.Stand(NpcCapabilities.ForgeArtisan, far: false);
            case PressOn.Trader:
            case PressOn.TraderRefused:
                _session.Trading.TryOpen(EntityId).Returns(state == PressOn.Trader);
                return this.Stand(NpcCapabilities.Trader, far: false);
            case PressOn.TradingSmithRefused:
                _session.IsNearForgeStation(Arg.Any<float>()).Returns(true);
                return this.Stand(NpcCapabilities.Trader | NpcCapabilities.ForgeArtisan, far: false);
            case PressOn.TalkGoalTrader:
                _fake.TalkGoals.Add(NpcArchetype);
                _session.IsNearForgeStation(Arg.Any<float>()).Returns(true);
                _session.Trading.TryOpen(EntityId).Returns(true);
                return this.Stand(NpcCapabilities.Trader | NpcCapabilities.ForgeArtisan, far: false);
            case PressOn.TalkGoalTraderFar:
                _fake.TalkGoals.Add(NpcArchetype);
                _session.Trading.TryOpen(EntityId).Returns(true);
                return this.Stand(NpcCapabilities.Trader | NpcCapabilities.ForgeArtisan, far: true);
            case PressOn.TalkGoalAuction:
                _fake.TalkGoals.Add(NpcArchetype);
                _session.Auction.TryOpen().Returns(true);
                return this.Stand(NpcCapabilities.Auction, far: false);
            case PressOn.TalkGoal:
                _fake.TalkGoals.Add(NpcArchetype);
                return this.Stand(NpcCapabilities.None, far: false);
            case PressOn.Player:
                this.Remotes(Other(EntityId, aim));
                return s_ground;
            case PressOn.Opponent:
                _session.Duels.Current.Returns(new DuelView(DuelPhase.Fighting, false, EntityId, "Bo", aim, 200f, default, default, null));
                this.Remotes(Other(EntityId, aim));
                return s_ground;
            case PressOn.Monster:
                this.Remotes(Monster(EntityId, aim));
                return s_ground;
            case PressOn.MonsterThenPlayer:
                this.Remotes(Monster(EntityId, aim), Other(EntityId + 1, aim));
                return s_ground;
            case PressOn.PlayerThenMonster:
                this.Remotes(Other(EntityId + 1, aim), Monster(EntityId, aim));
                return s_ground;
            case PressOn.MonsterThenAuction:
                _session.Auction.TryOpen().Returns(true);
                _session.GetNpcCapabilities(NpcArchetype).Returns(NpcCapabilities.Auction);
                this.Remotes(Monster(EntityId + 1, aim), Npc(EntityId, NpcArchetype, aim));
                return s_ground;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }
    }

    // An NPC under the cursor; far means beyond the reach of the NPC clicks, the cursor still on it.
    private Vector2 Stand(NpcCapabilities capabilities, bool far)
    {
        Vector2 at = far ? new Vector2(150f, 250f) : s_ground;
        Vector2 aim = _camera.ScreenToWorld(in at);
        _session.GetNpcCapabilities(NpcArchetype).Returns(capabilities);
        this.Remotes(Npc(EntityId, NpcArchetype, aim));
        return at;
    }

    private bool BannerAt(Vector2 point)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        bool hit = hud.Elements.Minimap.TryHandleMinimapNavigationBannerClick(_fake, point, 1280);
        if (hit)
        {
            _scene.HudRenderer!.State.Windows.CloseAll();
            hud.Map.Exploration.Map.Way.RecordDeath(_player + new Vector2(900f, 0f), 32f);
            hud.Map.Exploration.Map.Way.TrackDeath(true);
        }

        return hit;
    }

    private bool IsBetweenSlots(Vector2 point)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        Vector2 aside = new(8f, 0f);
        return !hud.Elements.Hotbar.TryHitTestHotbar(point, 1280, 720, out _) &&
            hud.Elements.Hotbar.TryHitTestHotbar(point - aside, 1280, 720, out _) && hud.Elements.Hotbar.TryHitTestHotbar(point + aside, 1280, 720, out _);
    }

    private bool IsOnSkillBarBorder(Vector2 point)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        return hud.Elements.SkillBar.IsOverSkillBar(_fake, point, 1280, 720) && !hud.Elements.SkillBar.TryHitTestSkill(_fake, point, 1280, 720, out _);
    }

    private void OpenStatusDetails()
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        _session.LocalStatusEffects.Returns(new List<LocalStatusEffect> { new(1, 1, 30f, 60f, 1f, 0, 0) });
        Vector2 icon = this.FindPoint(p => hud.Elements.StatusStrip.IsOverStatusStrip(_fake, p, 1280));
        hud.Elements.StatusStrip.TryHandleStatusStripClick(_fake, icon, 1280).Should().BeTrue();
    }

    // The palette's demolish button, found by clicking; the palette is left open with no order armed.
    private bool DemolishOrderAt(Vector2 point)
    {
        BuildPaletteState palette = this.Hud.BuildPalette;
        _ = _scene.HudRenderer!.Elements.BuildPalette.TryHandleBuildPaletteClick(_fake, point, 1280, 720);
        bool hit = palette.ToolMode == BuildToolMode.Demolish;
        palette.SelectOrderTool(BuildToolMode.None);
        palette.IsOpen = true;
        return hit;
    }

    private void Wall(Vector2 at)
    {
        StructureCatalog.LoadEmbedded().TryGet(StructureKind.WoodWall, out StructureDefinition wall).Should().BeTrue();
        StructureTile tile = wall.CreateTile();
        _world.Buildings.PlaceStructure((int)MathF.Floor(at.X / 32f), (int)MathF.Floor(at.Y / 32f), in tile);
    }

    private void Remotes(params RemoteEntityView[] entities) => _session.RemoteEntities.Returns([.. entities]);

    private static RemoteEntityView Other(ulong id, Vector2 position) =>
        new(id, EntityKind.Player, "Bo", position, Vector2.Zero, 8f, 100f, 100f);
}
