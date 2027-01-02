// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Economy.Stations;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Windows;
using Carbon.App.Hud.Windows.Menus;
using Carbon.App.Hud.Windows.PlayerTabs;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Hud.Windows.Storage;
using Carbon.App.Ui.Menu.Widgets.Emblems;

namespace Carbon.App.Hud.Composition;

/// <summary>The HUD's windows and the player window's tabs, registered here once, in the order they are drawn in.</summary>
internal sealed class WindowCatalog : IDisposable
{
    internal WindowCatalog(HudSurface surface, ElementCatalog elements, LandMap map, ToastFeedWidget feed, TimeProvider time, IWorldSession session)
    {
        // Every window is registered here, once, in the order they are drawn in.
        this.InventoryTab = new InventoryTab(surface, feed, new InventoryViews(session, session, session, session), session.Bag, session.Storage);
        this.CharacterTab = new CharacterTab(surface, session, session, session, session.Achievements);
        StationSwitch stations = new();
        this.CraftingTab = new CraftingTab(surface, stations, session, session, session, session, session.Bag);
        this.SkillsTab = new SkillsTab(surface, session, session);
        WindowRegistry windows = surface.State.Windows;
        this.SettingsWindow = windows.Register(new SettingsWindow(surface, this.Icons, session.Rift, session.Tower, session));
        this.PlayerWindow = windows.Register(new PlayerWindow(this.InventoryTab, this.CharacterTab, this.CraftingTab, this.SkillsTab, session));
        this.SkillMasterWindow = windows.Register(new SkillMasterWindow(surface, session, session, session.Trading, session));
        this.LuckyWheelWindow = windows.Register(new LuckyWheelWindow(surface, session.LuckyWheel, session, session, session, session));
        this.TowerWindow = windows.Register(new TowerWindow(surface, session.Tower, session, session, session));
        this.FestivalWindow = windows.Register(new FestivalWindow(surface, session.Season, session, session));
        this.QuestWindow = windows.Register(new QuestWindow(surface, session.Quests, session, session, session));
        this.RiftWindow = windows.Register(new RiftWindow(surface, session.Rift, session, session, session));
        this.WaystoneWindow = windows.Register(new WaystoneWindow(surface, map.Villages, session.Travel, session, session));
        RepairWindow repair = new(surface, stations, session.Repair, session, session);
        ForgeWindow forge = new(surface, feed, stations, session, session, session.Forge);
        this.TradeWindow = windows.Register(new TradeWindow(surface, new TradeDoors(feed, repair, this.SkillMasterWindow, forge), time, session.Trading, session, session, session));
        this.RepairWindow = windows.Register(repair);
        this.FurnaceWindow = windows.Register(new FurnaceWindow(surface, feed, session.Smelting, session, session));
        this.ChestWindow = windows.Register(new ChestWindow(surface, feed, time, session.Storage, session, session));
        this.GuildVaultWindow = windows.Register(new GuildVaultWindow(surface, feed, time, session.Social, session, session));
        this.AuctionWindow = windows.Register(new AuctionWindow(surface, feed, time, session.Auction, session, session, new AuctioneerReach(session, session)));
        this.MailWindow = windows.Register(new MailWindow(surface, feed, time, session.Mail, session, session));
        this.PlayerTradeWindow = windows.Register(new PlayerTradeWindow(surface, time, session.PlayerTrade, session, session));
        this.ForgeWindow = windows.Register(forge);
        this.SocialWindow = windows.Register(new SocialWindow(surface, elements.PlayerTarget, session.Social, session.Chat, session, session));
        this.BountyBoardWindow = windows.Register(new BountyBoardWindow(surface, session.Bounties, session, session));
        this.InnBoardWindow = windows.Register(new InnBoardWindow(surface, map.Villages, session));
        this.CodexWindow = windows.Register(new CodexWindow(surface, session, session, session.Codex, session.Achievements, map.Exploration.Map.Chunks, new CodexStatusIcons()));
        this.PetsWindow = windows.Register(new PetsWindow(surface, time, session, session.Pets, session));
        this.WorldMapWindow = windows.Register(map.Window);
        _ = new StationScreenSwitcher(stations, this.PlayerWindow, this.CraftingTab, forge, repair, session);
    }

    /// <summary>Gets the icons of the mod packs the settings window lists.</summary>
    internal ModPackIconCache Icons { get; } = new();

    /// <summary>Gets the Inventory tab of the player window.</summary>
    public InventoryTab InventoryTab { get; }

    /// <summary>Gets the Character tab of the player window.</summary>
    public CharacterTab CharacterTab { get; }

    /// <summary>Gets the Crafting tab of the player window.</summary>
    public CraftingTab CraftingTab { get; }

    /// <summary>Gets the Skills tab of the player window.</summary>
    public SkillsTab SkillsTab { get; }

    /// <summary>Gets the player window.</summary>
    public PlayerWindow PlayerWindow { get; }

    /// <summary>Gets the repair window.</summary>
    public RepairWindow RepairWindow { get; }

    /// <summary>Gets the furnace window.</summary>
    public FurnaceWindow FurnaceWindow { get; }

    /// <summary>Gets the chest window.</summary>
    public ChestWindow ChestWindow { get; }

    /// <summary>Gets the guild vault window.</summary>
    public GuildVaultWindow GuildVaultWindow { get; }

    /// <summary>Gets the auction window.</summary>
    public AuctionWindow AuctionWindow { get; }

    /// <summary>Gets the mail window.</summary>
    public MailWindow MailWindow { get; }

    /// <summary>Gets the player trade window.</summary>
    public PlayerTradeWindow PlayerTradeWindow { get; }

    /// <summary>Gets the bounty board window.</summary>
    public BountyBoardWindow BountyBoardWindow { get; }

    /// <summary>Gets the board of an inn.</summary>
    public InnBoardWindow InnBoardWindow { get; }

    /// <summary>Gets the settings window.</summary>
    public SettingsWindow SettingsWindow { get; }

    /// <summary>Gets the trader window.</summary>
    public TradeWindow TradeWindow { get; }

    /// <summary>Gets the forge window.</summary>
    public ForgeWindow ForgeWindow { get; }

    /// <summary>Gets the world map window.</summary>
    public WorldMapWindow WorldMapWindow { get; }

    /// <summary>Gets the Social window.</summary>
    public SocialWindow SocialWindow { get; }

    /// <summary>Gets the Codex window.</summary>
    public CodexWindow CodexWindow { get; }

    /// <summary>Gets the pet window.</summary>
    public PetsWindow PetsWindow { get; }

    /// <summary>Gets the Skill Master window.</summary>
    public SkillMasterWindow SkillMasterWindow { get; }

    /// <summary>Gets the Lucky Wheel window.</summary>
    public LuckyWheelWindow LuckyWheelWindow { get; }

    /// <summary>Gets the tower window.</summary>
    public TowerWindow TowerWindow { get; }

    /// <summary>Gets the quest book.</summary>
    public QuestWindow QuestWindow { get; }

    /// <summary>Gets the festival shop.</summary>
    public FestivalWindow FestivalWindow { get; }

    /// <summary>Gets the rift window.</summary>
    public RiftWindow RiftWindow { get; }

    /// <summary>Gets the waystone window (ADR-126).</summary>
    public WaystoneWindow WaystoneWindow { get; }

    public void Dispose() => this.Icons.Dispose();
}
