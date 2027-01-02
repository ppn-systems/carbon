// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Hud.Settings;
using Carbon.App.Hud.Windows;
using Carbon.App.Hud.Windows.Menus;
using Carbon.App.Hud.Windows.PlayerTabs;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Hud.Windows.Storage;
using Carbon.App.Hud.Reveal;
using Carbon.App.Ui.Fonts;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.App.Hud.Composition;

/// <summary>
/// The HUD: owns its elements, its windows, the step of a frame and its drawing, and lends each by name.
/// </summary>
public sealed class HudOverlay : IDisposable
{
    private readonly HudResources _resources;
    private readonly HudSurface _surface;
    private readonly WindowCatalog _windows;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="HudOverlay"/> class. GPU resources (geometry batch, fonts, UI
    /// skin) are created on first use, from the thread that renders, so construction needs no GL context.
    /// </summary>
    /// <param name="session">The session whose ports the windows and elements are built with.</param>
    /// <param name="device">OpenGL graphics device the HUD renders with.</param>
    /// <param name="stores">Where the player's maps, settings and heroes and the resources are.</param>
    /// <param name="artRepository">Optional injected declarative vector-art repository (DIP).</param>
    /// <param name="state">Window state the scene owns and drives; a new one when <see langword="null"/>.</param>
    /// <param name="uiScale">The UI scale shared with the menus; a private one (from <see cref="Settings"/>) when <see langword="null"/>.</param>
    /// <param name="time">The clock the windows pace requests and questions by; the system clock when <see langword="null"/>.</param>
    public HudOverlay(
        IWorldSession session,
        IGraphicsDevice device,
        HudStores stores,
        IVectorArtLibrary? artRepository = null,
        HudState? state = null,
        UiScaleState? uiScale = null,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(stores);
        ResourceRoots resources = stores.Resources;
        PlayerFiles files = stores.Files ?? PlayerFiles.InMemory();
        this.Settings = files.Settings.Settings;
        GameText.UseKeys(this.Settings.Keys.Bindings);
        bool ownsUi = uiScale is null;
        UiScaleState ui = uiScale ?? new UiScaleState(() => this.Settings.Display.UiScaleChoice);
        ui.Choice = this.Settings.Display.UiScaleChoice;
        _resources = new HudResources(device, ui, ownsUi, resources);
        this.State = state ?? new HudState();
        _surface = new HudSurface(this.State, files, _resources) { Art = artRepository ?? VectorArtLibrary.LoadOrDefault(resources), Cards = new ItemCardFactory(session, session) };

        ToastFeedWidget toasts = new();
        this.Map = new LandMap(_surface, stores.MapsDirectory, toasts, session);
        UnderworldSense underworld = new();
        this.Reveal = new HudReveal(
            id => session.Items.GetDisplayName(id),
            id => (byte)ItemRarities.Of(session.Items.Rules, id),
            () => this.Settings.Display.ReduceMotion,
            _surface.Cards.Card());
        RevealVeil veil = new(session, this.Reveal);
        _surface.Veil = veil;
        this.Elements = new ElementCatalog(_surface, this.Map, toasts, session, underworld);
        _windows = new WindowCatalog(_surface, this.Elements, this.Map, toasts, time ?? TimeProvider.System, session);
        this.Input = new InputRouting(_surface, this.State.Windows, this.WorldMapWindow, this.CodexWindow, this.PetsWindow, this.Elements.StatusStrip, this.Elements.DeathScreen);
        this.Typing = new TypingRouting(_surface, this.State.Windows, this.Input);
        this.Flight = new TownFlight();
        this.Climb = new DeepClimb();
        this.Stepper = new FrameStepper(
            _surface, this.Elements, this.ForgeWindow, this.Flight, this.Climb, this.Reveal, new BagOpeningWatch(
                this.Reveal, session, veil, session, () => session.LocalPlayerInterpolatedPosition, this.State.Reactions), underworld);
        this.Painter = new FramePainter(_surface, this.Elements, this.Input, this.Flight, this.Climb, this.Stepper, this.Reveal);
        this.Toasts = toasts;
    }

    /// <summary>Gets the elements, with the orders the passes take them in.</summary>
    public ElementCatalog Elements { get; }

    /// <summary>Gets what the HUD knows of the land: the explored map and the minimap.</summary>
    internal LandMap Map { get; }

    /// <summary>Gets the step of a frame: call it first.</summary>
    public FrameStepper Stepper { get; }

    /// <summary>Gets the drawing of a frame: call it after the step.</summary>
    public FramePainter Painter { get; }

    /// <summary>Gets the HUD's hit-tests, clicks, scrolls and text input (window pixels in, mapped onto the canvas).</summary>
    public InputRouting Input { get; }

    /// <summary>Gets the screen that shows what was drawn for the hero, over everything else of the HUD.</summary>
    public HudReveal Reveal { get; }

    /// <summary>Gets the flight that covers the world on the way into or out of the sky.</summary>
    internal TownFlight Flight { get; }

    internal DeepClimb Climb { get; }

    /// <summary>Gets the toasts on screen; other parts push their notices into them.</summary>
    internal ToastFeedWidget Toasts { get; }

    /// <summary>Gets what every part that takes the mouse shares: the game window, the drawn quality and the card places.</summary>
    internal HudSurface Surface => _surface;

    /// <summary>Gets where typed letters and editing keys go.</summary>
    public TypingRouting Typing { get; }

    /// <summary>Gets the persisted client HUD &amp; display settings.</summary>
    public UiSettings Settings { get; }

    /// <summary>Gets the window state this HUD draws (owned and driven by the scene, audit OOP-3).</summary>
    public HudState State { get; }

    /// <summary>
    /// Gets the fonts of the world's plates, names and numbers: the HUD's own, at the UI scale (<see cref="UiScale"/>).
    /// </summary>
    public GameFontSet Fonts => _resources.ActiveHudFontSet;

    /// <summary>Gets the faces of the numbers over the world, baked at the UI scale.</summary>
    public NumberFontSet NumberFonts => _resources.NumberFonts;

    /// <summary>
    /// Gets the UI scale the HUD shares with the menus (docs/art/menu-ui.md rule 21). Every method here takes the mouse and
    /// the viewport in window pixels and maps them onto the scale's canvas itself.
    /// </summary>
    public UiScaleState UiScale => _resources.UiScale;

    /// <summary>Gets the Inventory tab of the player window.</summary>
    public InventoryTab InventoryTab => _windows.InventoryTab;

    /// <summary>Gets the Character tab of the player window.</summary>
    public CharacterTab CharacterTab => _windows.CharacterTab;

    /// <summary>Gets the Crafting tab of the player window.</summary>
    public CraftingTab CraftingTab => _windows.CraftingTab;

    /// <summary>Gets the Skills tab of the player window.</summary>
    public SkillsTab SkillsTab => _windows.SkillsTab;

    /// <summary>Gets the player window.</summary>
    public PlayerWindow PlayerWindow => _windows.PlayerWindow;

    /// <summary>Gets the repair window.</summary>
    public RepairWindow RepairWindow => _windows.RepairWindow;

    /// <summary>Gets the furnace window.</summary>
    public FurnaceWindow FurnaceWindow => _windows.FurnaceWindow;

    /// <summary>Gets the chest window.</summary>
    public ChestWindow ChestWindow => _windows.ChestWindow;

    /// <summary>Gets the guild vault window.</summary>
    public GuildVaultWindow GuildVaultWindow => _windows.GuildVaultWindow;

    /// <summary>Gets the auction window.</summary>
    public AuctionWindow AuctionWindow => _windows.AuctionWindow;

    /// <summary>Gets the mail window.</summary>
    public MailWindow MailWindow => _windows.MailWindow;

    /// <summary>Gets the player trade window.</summary>
    public PlayerTradeWindow PlayerTradeWindow => _windows.PlayerTradeWindow;

    /// <summary>Gets the bounty board window.</summary>
    public BountyBoardWindow BountyBoardWindow => _windows.BountyBoardWindow;

    /// <summary>Gets the board of an inn.</summary>
    public InnBoardWindow InnBoardWindow => _windows.InnBoardWindow;

    /// <summary>Gets the settings window.</summary>
    public SettingsWindow SettingsWindow => _windows.SettingsWindow;

    /// <summary>Gets the trader window.</summary>
    public TradeWindow TradeWindow => _windows.TradeWindow;

    /// <summary>Gets the forge window.</summary>
    public ForgeWindow ForgeWindow => _windows.ForgeWindow;

    /// <summary>Gets the world map window.</summary>
    public WorldMapWindow WorldMapWindow => _windows.WorldMapWindow;

    /// <summary>Gets the Social window.</summary>
    public SocialWindow SocialWindow => _windows.SocialWindow;

    /// <summary>Gets the Codex window.</summary>
    public CodexWindow CodexWindow => _windows.CodexWindow;

    /// <summary>Gets the pet window.</summary>
    public PetsWindow PetsWindow => _windows.PetsWindow;

    /// <summary>Gets the Skill Master window.</summary>
    public SkillMasterWindow SkillMasterWindow => _windows.SkillMasterWindow;

    /// <summary>Gets the Lucky Wheel window.</summary>
    public LuckyWheelWindow LuckyWheelWindow => _windows.LuckyWheelWindow;

    /// <summary>Gets the tower window.</summary>
    public TowerWindow TowerWindow => _windows.TowerWindow;

    /// <summary>Gets the quest book.</summary>
    public QuestWindow QuestWindow => _windows.QuestWindow;

    /// <summary>Gets the festival shop.</summary>
    public FestivalWindow FestivalWindow => _windows.FestivalWindow;

    /// <summary>Gets the rift window.</summary>
    public RiftWindow RiftWindow => _windows.RiftWindow;

    /// <summary>Gets the waystone window (ADR-126).</summary>
    public WaystoneWindow WaystoneWindow => _windows.WaystoneWindow;

    /// <summary>Replaces the shared vector-art repository after a live client mod asset reload (ADR-071).</summary>
    public void UpdateVectorArt(IVectorArtLibrary? art)
    {
        _windows.Icons.Clear();
        _surface.Art = art;
    }

    /// <summary>Opens the Settings modal on <paramref name="page"/>.</summary>
    /// <param name="page">Settings page to show.</param>
    public void OpenSettings(SettingsPage page = SettingsPage.Menu)
    {
        this.State.IsVisible = true; // a menu that is not drawn would still block the keys
        this.State.Windows.CloseAll();
        this.State.Windows.Open(this.SettingsWindow);
        this.SettingsWindow.Widget.SelectTab(page);
    }

    /// <summary>
    /// Returns the plate over the world that <paramref name="mouse"/>, in window pixels, is on. There is none while the HUD
    /// is hidden or a window stands in its place.
    /// </summary>
    internal PlateKind PlateAt(Vector2 mouse, int windowWidth, int windowHeight) =>
        this.State.IsVisible && !this.State.Windows.HasOpen && windowWidth > 0 && windowHeight > 0
            ? ElementPasses.HitPlate(this.Elements.Composition.MainHud, mouse, windowWidth, windowHeight)
            : PlateKind.None;

    /// <summary>Closes what a press beside it closes: the open effect details and the chat's name menu.</summary>
    internal void CloseMenus()
    {
        _ = this.Elements.StatusStrip.CloseStatusEffectDetails();
        this.State.Chat.Menu.Close();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            this.Map.Dispose();
            _windows.Dispose();
            this.Flight.Dispose();
            _resources.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
