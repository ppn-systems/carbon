// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Abstractions.Localization;
using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Tower;
using Carbon.Desktop.Hud.Villages;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Hud.Windows;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Clock;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Screen-space MMORPG HUD facade composing single-responsibility RPG widgets
/// framed by <see cref="NineSliceUiSkin"/> + <see cref="UiPalette"/> in strict 3-pass Z order (SRP / ISP / DIP).
/// </summary>
public sealed class HudOverlayRenderer : IDisposable, IInventoryInputHud
{
    private readonly HudResourceSet _resources;
    private readonly HudSurface _surface;
    private readonly HudColumn _column;
    private readonly InvitationElement _invitations;
    private readonly DuelBannerElement _duelBanner;
    private readonly WorldExplorationTracker _exploration;
    private readonly KnownVillages _villages;
    private readonly TownFlight _townFlight = new();
    private readonly ModalLayerRenderer _modalLayer;
    private IVectorArtLibrary? _art;
    private readonly MinimapRadarWidget _minimap;
    private readonly WorldMapModalWidget _worldMap;
    private readonly DayNightClockWidget _clock = new();
    private readonly HotbarWidget _hotbar;
    private readonly SkillBarWidget _skillBar;
    private readonly HudUiState _state;
    private readonly HudComposition _composition;
    private readonly BuildPaletteWidget _buildPalette = new();
    private readonly ModPackIconCache _modIconCache = new();
    private readonly StatusEffectStripWidget _statusStrip = new();
    private readonly DamageVignetteWidget _vignette = new();
    private readonly ChatPanelWidget _chat;
    private readonly PlayerTargetElement _playerTarget;
    private readonly ToastsElement _toasts;
    private readonly WorldEventBannerElement _worldEvent;
    private readonly ConnectionBannerElement _connection;
    private readonly LevelUpBannerElement _levelUp;
    private readonly TargetFrameElement _target;
    private readonly ModAssetSyncBannerElement _modSync;
    private readonly AchievementBannerElement _achievement;
    private readonly VillageBannerElement _village;

    private float _animTime;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="HudOverlayRenderer"/> class. GPU resources (geometry batch, fonts, UI
    /// skin) are created on first use, from the thread that renders, so construction needs no GL context.
    /// </summary>
    /// <param name="device">OpenGL graphics device the HUD renders with.</param>
    /// <param name="mapsDirectory">The folder of the player's maps; <see cref="string.Empty"/> stores nothing.</param>
    /// <param name="artRepository">Optional injected declarative vector-art repository (DIP).</param>
    /// <param name="state">Window state the scene owns and drives; a new one when <see langword="null"/>.</param>
    /// <param name="uiScale">The UI scale shared with the menus; a private one (from <see cref="Settings"/>) when <see langword="null"/>.</param>
    /// <param name="files">The player's settings and heroes; kept in memory only when <see langword="null"/>.</param>
    /// <param name="time">The clock the windows pace requests and questions by; the system clock when <see langword="null"/>.</param>
    public HudOverlayRenderer(
        IGraphicsDevice device,
        string mapsDirectory,
        IVectorArtLibrary? artRepository = null,
        HudUiState? state = null,
        UiScaleState? uiScale = null,
        PlayerFiles? files = null,
        TimeProvider? time = null)
    {
        time ??= TimeProvider.System;
        ArgumentNullException.ThrowIfNull(device);
        _exploration = new WorldExplorationTracker(mapsDirectory);
        files ??= PlayerFiles.InMemory();
        this.Settings = files.Settings.Settings;
        GameText.UseKeys(this.Settings.Keys.Bindings);
        bool ownsUi = uiScale is null;
        UiScaleState ui = uiScale ?? new UiScaleState(() => this.Settings.Display.UiScaleChoice);
        ui.Choice = this.Settings.Display.UiScaleChoice;
        _resources = new HudResourceSet(device, ui, ownsUi);
        _state = state ?? new HudUiState();
        _hotbar = new HotbarWidget(_state.Reactions);
        _skillBar = new SkillBarWidget(_state.Reactions);
        _modalLayer = new ModalLayerRenderer(_state.Windows);
        _villages = new KnownVillages(_exploration.Map);
        _chat = new ChatPanelWidget(_state.Chat) { Villages = _villages };
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault();
        _minimap = new MinimapRadarWidget(device);
        _worldMap = new WorldMapModalWidget(device);
        _surface = new HudSurface(_state, files, _resources) { Art = _art };
        _column = new HudColumn(_surface, _minimap, _worldMap, _clock, _statusStrip);

        this.WorldMapWindow = new WorldMapWindow(_surface, _worldMap, _exploration);
        _toasts = new ToastsElement(_surface, _column);
        _playerTarget = new PlayerTargetElement(_surface);
        _connection = new ConnectionBannerElement(_surface);
        _levelUp = new LevelUpBannerElement(_surface);
        _achievement = new AchievementBannerElement(_surface);
        _village = new VillageBannerElement(_surface);
        _target = new TargetFrameElement(_surface);
        _modSync = new ModAssetSyncBannerElement(_surface);
        _worldEvent = new WorldEventBannerElement(_surface);
        this.SkillBar = new SkillBarElement(_surface, _skillBar);
        this.StatusStrip = new StatusEffectsElement(_surface, _statusStrip);
        this.DeathScreenPanel = new DeathScreenElement(_surface);
        _invitations = new InvitationElement(_surface);
        _duelBanner = new DuelBannerElement(_surface);
        this.RiftRunDisplay = new RiftRunElement(_surface);
        PlayerFrameElement playerFrame = new(_surface);
        PinnedTrackerElement pinned = new(_surface, _column, _toasts.Feed);
        BountyTrackerElement bounties = new(_column);
        QuestTrackerElement quests = new(_column);
        DefenceBannerElement defence = new(_surface);
        _toasts.MakeRoomFor(_levelUp, _achievement, _worldEvent, defence, _duelBanner, _village);

        // Every element is named here: its line in the list that says when it draws is all a new one needs.
        _composition = new HudComposition
        {
            MainHud =
            [
                new UnderwaterVeilElement(_surface),
                _target,
                new ClockElement(_surface, _clock),
                new MailIconElement(_surface, _column),
                this.MinimapPanel = new MinimapElement(_surface, _minimap, _exploration, this.WorldMapWindow),
                new WayArrowsElement(_surface, _villages),
                playerFrame,
                _playerTarget,
                new PetFrameElement(_surface),
                _invitations,
                new TreasureTrackerElement(_surface, _column),
                new WorldBossElement(_column),
                new GuildWarElement(_surface),
                quests,
                new PartyFrameElement(_surface),
                pinned,
                bounties,
                this.Hotbar = new HotbarElement(_surface, _hotbar),
                this.BuildPalette = new BuildPaletteElement(_surface, _buildPalette),
                new OxygenBarElement(),
                this.TowerRunDisplay = new TowerRunElement(_surface),
                this.RiftRunDisplay,
                this.SkillBar,
                new VillageSignElement(_surface),
                new InteractPromptElement(_surface),
                _levelUp,
                _achievement,
                _worldEvent,
                _village,
                defence,
                _duelBanner,
                this.ChatPanel = new ChatElement(_surface, _chat),
                _toasts,
                this.StatusStrip,
            ],

            // Clocks and feeds, before the GPU resources are ensured. The mod sync banner makes room for the connection
            // banner stepped before it.
            StepOrder = [playerFrame, _worldEvent, _connection, _modSync, _levelUp, _achievement, _village, pinned, this.DeathScreenPanel],
            WorldReadOrder = [_target, _playerTarget],

            // After the column inset is applied; the skill bar starts under the status strip's last row.
            LayoutOrder = [this.StatusStrip, this.SkillBar, quests, bounties, _duelBanner, this.RiftRunDisplay],
            DeathVeil = [new DeathVeilElement(_surface)],
            DeathScreen = [this.DeathScreenPanel],
            CoveredNotices = [_toasts],
            ConnectionBanner = [_connection],
            ModAssetSyncBanner = [_modSync],
        };

        // Every window is registered here, once, in the order they are drawn in.
        this.InventoryTab = new InventoryTab(_surface);
        this.CharacterTab = new CharacterTab(_surface);
        this.CraftingTab = new CraftingTab(_surface);
        this.SkillsTab = new SkillsTab(_surface);
        HudWindowRegistry windows = _state.Windows;
        this.SettingsWindow = windows.Register(new SettingsWindow(_surface, _modIconCache));
        this.PlayerWindow = windows.Register(new PlayerWindow(this.InventoryTab, this.CharacterTab, this.CraftingTab, this.SkillsTab));
        this.SkillMasterWindow = windows.Register(new SkillMasterWindow(_surface));
        this.LuckyWheelWindow = windows.Register(new LuckyWheelWindow(_surface));
        this.TowerWindow = windows.Register(new TowerWindow(_surface));
        this.FestivalWindow = windows.Register(new FestivalWindow(_surface));
        this.QuestWindow = windows.Register(new QuestWindow(_surface));
        this.RiftWindow = windows.Register(new RiftWindow(_surface));
        this.WaystoneWindow = windows.Register(new WaystoneWindow(_surface, _villages));
        RepairWindow repair = new(_surface);
        ForgeWindow forge = new(_surface, _toasts.Feed);
        this.TradeWindow = windows.Register(new TradeWindow(_surface, _toasts.Feed, repair, this.SkillMasterWindow, forge, time));
        this.RepairWindow = windows.Register(repair);
        this.FurnaceWindow = windows.Register(new FurnaceWindow(_surface, _toasts.Feed));
        this.ChestWindow = windows.Register(new ChestWindow(_surface, _toasts.Feed, time));
        this.GuildVaultWindow = windows.Register(new GuildVaultWindow(_surface, _toasts.Feed, time));
        this.AuctionWindow = windows.Register(new AuctionWindow(_surface, _toasts.Feed, time));
        this.MailWindow = windows.Register(new MailWindow(_surface, _toasts.Feed, time));
        this.PlayerTradeWindow = windows.Register(new PlayerTradeWindow(_surface, time));
        this.ForgeWindow = windows.Register(forge);
        this.SocialWindow = windows.Register(new SocialWindow(_surface, _playerTarget));
        this.BountyBoardWindow = windows.Register(new BountyBoardWindow(_surface));
        this.CodexWindow = windows.Register(new CodexWindow(_surface));
        this.PetsWindow = windows.Register(new PetsWindow(_surface));
        _ = windows.Register(this.WorldMapWindow);

        this.Input = new HudInput(_surface, windows, this.WorldMapWindow, this.CodexWindow, this.PetsWindow, this.StatusStrip);
    }

    /// <summary>Gets the elements in the order each pass takes them (tests).</summary>
    internal HudComposition Composition => _composition;

    /// <summary>Gets the minimap and its hit-tests.</summary>
    public MinimapElement MinimapPanel { get; }

    /// <summary>Gets the skill bar and its hit-test.</summary>
    public SkillBarElement SkillBar { get; }

    /// <summary>Gets the hotbar and its hit-test.</summary>
    public HotbarElement Hotbar { get; }

    /// <summary>Gets the creative build palette and its clicks.</summary>
    public BuildPaletteElement BuildPalette { get; }

    /// <summary>Gets the tower run display and its Leave button.</summary>
    public TowerRunElement TowerRunDisplay { get; }

    /// <summary>Gets the rift run display and its Leave button.</summary>
    public RiftRunElement RiftRunDisplay { get; }

    /// <summary>Gets the chat panel and its clicks.</summary>
    public ChatElement ChatPanel { get; }

    /// <summary>Gets the status effect strip and its clicks.</summary>
    public StatusEffectsElement StatusStrip { get; }

    /// <summary>Gets the death screen and its button rectangles.</summary>
    public DeathScreenElement DeathScreenPanel { get; }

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

    /// <summary>Gets the HUD's hit-tests, clicks, scrolls and text input (window pixels in, mapped onto the canvas).</summary>
    public HudInput Input { get; }

    /// <summary>Gets the persisted client HUD &amp; display settings.</summary>
    public UiSettings Settings { get; }

    /// <summary>Gets or sets the graphics quality the renderer draws with (<see cref="GraphicsQuality"/> in use, not a setting).</summary>
    public GraphicsQuality QualityInUse
    {
        get => _surface.QualityInUse;
        set => _surface.QualityInUse = value;
    }

    /// <summary>
    /// Gets the 1x font for world-space nameplates and floating combat text: they follow the camera zoom, not the UI
    /// scale. The HUD's own panels draw with the shared UI-scale font (<see cref="UiScale"/>).
    /// </summary>
    public BitmapFont Font => _resources.WorldFontSet.Ui;

    /// <summary>Gets the 1x <see cref="GameFontSet"/> for world-space overlays (boss nameplates, relic loot, damage numbers).</summary>
    public GameFontSet WorldFontSet => _resources.WorldFontSet;

    /// <summary>
    /// Gets the UI scale the HUD shares with the menus (docs/art/menu-ui.md rule 21). Every method here takes the mouse and
    /// the viewport in window pixels and maps them onto the scale's canvas itself.
    /// </summary>
    public UiScaleState UiScale => _resources.UiScale;

    /// <summary>Gets the window state this HUD draws (owned and driven by the scene, audit OOP-3).</summary>
    public HudUiState State => _state;

    /// <summary>Gets the server/local community mod list state bound to Settings &gt; Mods (ADR-071).</summary>
    public SettingsModState ModSettings => this.SettingsWindow.Widget.Mods.State;

    /// <summary>Replaces the shared vector-art repository after a live client mod asset reload (ADR-071).</summary>
    public void UpdateVectorArt(IVectorArtLibrary? art)
    {
        _art = art;
        _modIconCache.Clear();
        _surface.Art = art;
    }

    /// <inheritdoc/>
    void IInventoryInputHud.ClosePlayerWindow() => _state.Windows.Close(this.PlayerWindow);

    /// <inheritdoc/>
    int IInventoryInputHud.CarriedInventorySlot
    {
        get => this.InventoryTab.CarriedSlot;
        set => this.InventoryTab.CarriedSlot = value;
    }

    /// <summary>Sets where the world is played, so each server and local world keeps its own explored map (ADR-116).</summary>
    public string PlayPlace { set => _exploration.Map.Place = value; }

    /// <summary>Gets the inventory split/confirm dialog state (ADR-020).</summary>
    public InventoryDialogState InventoryDialog => this.InventoryTab.Widget.Question.State;

    /// <inheritdoc/>
    public CharacterMarks Marks => _state.Marks;

    /// <inheritdoc/>
    bool IInventoryInputHud.IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        // The inventory's close button counts as outside its window, so inventory input closes the window from it as
        // from any click outside. Not while an item is carried: a click outside drops that item.
        !(this.InventoryTab.CarriedSlot < 0 && this.PlayerWindow.ActiveTab == PlayerModalTab.Inventory &&
            this.Input.TryHitTestModalCloseButton(mousePos, viewportWidth, viewportHeight)) &&
        this.Input.IsPointInActiveModal(mousePos, viewportWidth, viewportHeight);

    /// <inheritdoc/>
    bool IInventoryInputHud.TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex) =>
        this.InventoryTab.TryHitTestInventorySlot(mousePos, viewportWidth, viewportHeight, out slotIndex);

    /// <inheritdoc/>
    InventoryDialogButton IInventoryInputHud.HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        this.InventoryTab.HitTestInventoryDialog(mousePos, viewportWidth, viewportHeight);

    /// <summary>Gets the active page of the Settings modal (for tests).</summary>
    internal SettingsPage CurrentSettingsPage => this.SettingsWindow.Widget.CurrentPage;

    /// <summary>Gets or sets the game window the display settings act on; <see langword="null"/> in tests and tools.</summary>
    public IGameWindow? Window
    {
        get => _surface.Window;
        set => _surface.Window = value;
    }

    /// <summary>Sets the audio output devices the Settings Audio page cycles through (ADR-057).</summary>
    public IReadOnlyList<string> AudioDevices
    {
        set => this.SettingsWindow.Widget.Audio.Devices = value;
    }

    /// <summary>Opens the Settings modal on <paramref name="page"/>.</summary>
    /// <param name="page">Settings page to show.</param>
    public void OpenSettings(SettingsPage page = SettingsPage.Menu)
    {
        _state.IsVisible = true; // a menu that is not drawn would still block the keys
        _state.Windows.CloseAll();
        _state.Windows.Open(this.SettingsWindow);
        this.SettingsWindow.Widget.SelectTab(page);
    }

    /// <summary>Marks a terrain chunk for a minimap &amp; explored-map re-bake (forwarded from the session's dirty-chunk feed).</summary>
    public void InvalidateMinimapChunk(int chunkX, int chunkY)
    {
        _minimap.InvalidateChunk(chunkX, chunkY);
        _exploration.Map.Chunks.Invalidate(chunkX, chunkY);
    }

    /// <summary>Gets whether a chat offer still waits for an answer.</summary>
    public bool HasOpenChatOffer => _chat.HasOpenOffer;

    /// <summary>Accepts the newest unanswered chat offer (<c>CARBON_PARTY=accept</c>).</summary>
    public bool AcceptOpenChatOffer(IChatSession session) => _chat.AcceptOpenOffer(session);

    /// <summary>Updates chunk exploration history, last-death capture, arrival checks, and async disk save.</summary>
    public void UpdateExploration(IWorldReadModel world, float frameDt, int maxChunksToBake = 4) =>
        _exploration.UpdateExploration(world, _art, _toasts.Feed, frameDt, maxChunksToBake);

    /// <summary>Follows the local player's death while the death screen holds the frame (ADR-122 D2).</summary>
    public void FollowDeath(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _exploration.FollowDeathInWorld(world);
    }

    /// <summary>Gets the explored map (tests).</summary>
    internal ExploredMap Explored => _exploration.Map;

    /// <summary>Queues a brief fading notification toast on the right edge of the HUD.</summary>
    /// <param name="message">The localized line.</param>
    /// <param name="tone">How the toast reads (its colours and how long it stays).</param>
    public void PushNotification(string message, NoticeTone tone = NoticeTone.Info) => _toasts.Feed.Push(message, tone);

    /// <summary>Gets the toasts on screen.</summary>
    internal ToastFeedWidget Toasts => _toasts.Feed;

    /// <summary>
    /// Returns the plate over the world that <paramref name="mouse"/>, in window pixels, is on. There is none while the HUD
    /// is hidden or a window stands in its place.
    /// </summary>
    internal PlateKind PlateAt(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight) =>
        _state.IsVisible && !_state.Windows.HasOpen && windowWidth > 0 && windowHeight > 0
            ? HudElementPasses.HitPlate(_composition.MainHud, world, mouse, windowWidth, windowHeight)
            : PlateKind.None;

    /// <summary>Closes what a press beside it closes: the open effect details and the chat's name menu.</summary>
    internal void CloseMenus()
    {
        _ = this.StatusStrip.CloseStatusEffectDetails();
        _state.Chat.Menu.Close();
    }

    /// <summary>Holds the realm breakthrough banner on screen for the current realm (screenshot previews).</summary>
    public void PreviewLevelUp(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Carbon.Progression.Config.PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        _levelUp.Show(realm?.Tier ?? 1, realm?.Code ?? "forsaken_stray", hold: true);
    }

    /// <summary>Shows the banner of a night event's phase.</summary>
    internal void PreviewWorldEvent(NightEventKind activeEvent, NightEventPhase phase) => _worldEvent.Show(activeEvent, phase);

    /// <summary>Holds the achievement banner on screen (screenshot previews).</summary>
    public void PreviewAchievement(string achievementId) => _achievement.Show(achievementId, hold: true);

    /// <summary>Gets the bottom of the achievement banner, 0 while none is drawn (tests).</summary>
    internal float AchievementBannerBottom(IWorldReadModel world) => _achievement.GetVisibleBottom(world);

    /// <summary>Gets whether the flight still covers the world, so that nothing reaches it or the HUD.</summary>
    public bool FlightCoversWorld => _townFlight.CoversWorld;

    /// <summary>Gets the server link state the banner shows (the preview's, else the session's as of the last <see cref="Update"/>).</summary>
    public SessionLinkState LinkState => _connection.State;

    /// <summary>Gets the window-pixel centre of inventory slot <paramref name="slotIndex"/> (screenshot previews).</summary>
    public Vector2 GetInventorySlotCenter(int slotIndex, int viewportWidth, int viewportHeight)
    {
        (_, viewportWidth, viewportHeight) = this.ToCanvas(Vector2.Zero, viewportWidth, viewportHeight);
        PlayerModalLayout layout = InventoryModalLayout.Compute(viewportWidth, viewportHeight, showCreativeCatalog: false);
        RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, slotIndex);
        return _resources.UiScale.ToWindow(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)));
    }

    /// <summary>Gets the screen centre of status icon <paramref name="index"/> (screenshot previews).</summary>
    public Vector2 GetStatusIconCenter(int index, int viewportWidth)
    {
        (_, viewportWidth) = this.ToCanvas(Vector2.Zero, viewportWidth);
        RectangleF icon = StatusEffectStripLayout.Icon(index, viewportWidth, this.Settings.Display.ShowMinimap, _statusStrip.ColumnInset);
        return _resources.UiScale.ToWindow(new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)));
    }

    /// <summary>Opens the details of <paramref name="effectId"/> (screenshot previews).</summary>
    public void OpenStatusEffectDetails(ushort effectId) => _statusStrip.Open(effectId);

    /// <summary>
    /// Advances the HUD's per-frame model once, before <see cref="Render"/>. Hidden or not, it stamps the trade clock, binds
    /// the character's marks, watches the flight and ages the notices. The rest (animation clock, forge, element clocks, target
    /// frames, column inset, modal transition, layout) waits for a shown HUD, a ready world and a window that is not empty.
    /// </summary>
    /// <param name="world">The world read model.</param>
    /// <param name="windowWidth">Window width in pixels.</param>
    /// <param name="windowHeight">Window height in pixels.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="feedback">Combat feedback that picks the monster target, if any.</param>
    /// <param name="aimedWorldPos">The aimed world position that picks the monster target, if any.</param>
    public void Update(
        IWorldReadModel world,
        int windowWidth,
        int windowHeight,
        float frameDt,
        Vector2? mouseWindowPos = null,
        CombatFeedbackTracker? feedback = null,
        Vector2? aimedWorldPos = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        // Stamped also while the HUD is hidden: the ring on the ground and the invitations count by it.
        _state.FrameTime = DateTimeOffset.UtcNow;

        if (world.IsReady)
        {
            _state.Marks.Bind(_surface.Heroes, world.ActiveCharacterId);
        }

        // A lost link must be seen, so a HUD hidden with F1 comes back with its banner.
        if ((_state.LinkPreview ?? world.LinkState) != SessionLinkState.Online)
        {
            _state.IsVisible = true;
        }

        _townFlight.Watch(world, _state.IsVisible);
        _toasts.Age(world, frameDt);
        if (!_state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        _resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = _resources.UiScale.CanvasWidth;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? _resources.UiScale.ToCanvas(mouseWindow) : null;

        _animTime += frameDt;
        _state.IsCreativeMode = world.IsLocalPlayerCreative;
        this.ForgeWindow.Step(frameDt, world);
        HudStep step = new(world, frameDt, viewportWidth, BackgroundMouse: null, feedback, aimedWorldPos, Covered: _state.Windows.IsCovering);
        HudElementPasses.Step(_composition.StepOrder, in step);

        _resources.EnsureReady();
        _resources.ReloadFontIfLanguageChanged();
        HudElementPasses.Prepare(_composition.WorldReadOrder, in step);
        _invitations.Arrange(frameDt);
        _column.ApplyInset(DayNightClockWidget.ExtraHeight(world.AuthoritativeTimeHour, world.AuthoritativeIsNight, world.AuthoritativeNightEvent, world.AuthoritativeNightEventPhase));

        _state.Windows.Transition.ReduceMotion = this.Settings.Display.ReduceMotion;
        if (_state.Windows.HasOpen)
        {
            _state.Chat.Menu.Close(); // a window has the screen, however it opened: no menu stays behind it
        }

        _state.Windows.Step(frameDt);
        HudStep layout = step with { BackgroundMouse = _state.Windows.HasOpen ? null : mouseScreenPos, Fonts = _resources.ActiveHudFontSet };
        HudElementPasses.Prepare(_composition.LayoutOrder, in layout);
        this.ArrangeTopStack(world, viewportWidth, frameDt);
        this.ArrangeLeftColumn(world, viewportWidth);
    }

    /// <summary>Gets where the top-centre cards start this frame (tests).</summary>
    internal HudTopStack TopStack => _surface.TopStack;

    // The war card is not drawn behind a window, so it holds no place there.
    internal static TopCard WarCardOf(HudUiState state) =>
        !state.IsSingleplayer && state.GuildWar is { } war && !state.Windows.IsCovering
            ? GuildWarWidget.CardOf(war)
            : default;

    // The left column's frames, stacked above the chat box.
    private void ArrangeLeftColumn(IWorldReadModel world, int viewportWidth)
    {
        bool shared = !_state.IsSingleplayer;
        _surface.LeftColumn.Arrange(
            ChatPanelLayout.GetPanelRect(viewportWidth, _resources.UiScale.CanvasHeight).Y,
            shared ? _playerTarget.Count : 0,
            shared ? _state.Party?.Members.Count ?? 0 : 0,
            PetFrameWidget.IsShown(world.Pets.View));
    }

    /// <summary>Gets where the left column's frames stand this frame (drawing and hit testing).</summary>
    public HudLeftColumn LeftColumn => _surface.LeftColumn;

    // Heights of the cards centred at the top, so none covers another.
    private void ArrangeTopStack(IWorldReadModel world, int viewportWidth, float frameDt)
    {
        TowerView tower = world.Tower.View;
        RiftView rift = world.Rift.View;
        BitmapFont font = _resources.ActiveHudFontSet.Ui;
        TopCards cards = new(
            War: WarCardOf(_state),
            Connection: _connection.CardOf(font, viewportWidth),
            ModSync: _modSync.CardOf(font, viewportWidth),
            Target: _target.Card,
            Instance: RunCardFold.IsFolded(world) ? default : tower.IsRunning ? TowerRunWidget.CardOf(in tower) : this.RiftRunDisplay.CardOf(in rift),
            Defence: DefenceBannerWidget.CardOf(world.Defence.View),
            LevelUp: _levelUp.CardOf(font, viewportWidth),
            WorldEvent: _worldEvent.CardOf(font, viewportWidth),
            Achievement: _achievement.CardOf(font, viewportWidth),
            Duel: _duelBanner.CardOf())
        { Village = _village.CardOf(font) };
        RectangleF banner = MinimapNavigationBanner.GetRect(viewportWidth, this.Settings.Display.ShowMinimap);
        _surface.TopStack.Arrange(in cards, banner.X - (viewportWidth * 0.5f), _resources.UiScale.CanvasHeight, frameDt);
    }

    /// <summary>
    /// Renders all screen-space RPG HUD widgets and active modals in strict 3-pass Z order. Call <see cref="Update"/> first
    /// in the same frame; this only draws (and moves the flight on after drawing its frame).
    /// </summary>
    public void Render(
        IWorldReadModel world,
        SpriteBatch spriteBatch,
        int windowWidth,
        int windowHeight,
        float frameDt,
        Vector2? mouseWindowPos = null,
        CombatFeedbackTracker? feedback = null,
        Vector2? playerWindowPos = null,
        float timeOfDayHour = 12f,
        float nightFactor = 0f,
        float rainIntensity = 0f,
        float nightDepth = 0f,
        float cameraZoom = CameraRig2D.RestingZoom)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (!_state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        // The HUD lays out on the shared UI-scale canvas (docs/art/menu-ui.md rule 21): every widget below works in canvas
        // units, the projection draws them Scale times larger and the mouse is mapped into the canvas here.
        _resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = _resources.UiScale.CanvasWidth;
        int viewportHeight = _resources.UiScale.CanvasHeight;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? _resources.UiScale.ToCanvas(mouseWindow) : null;
        Vector2? playerCanvasPos = playerWindowPos is { } playerWin ? _resources.UiScale.ToCanvas(playerWin) : null;

        Matrix4x4 screenProj = ScreenProjection.TopLeft(windowWidth / _resources.UiScale.Scale, windowHeight / _resources.UiScale.Scale);
        _resources.UiSkin.PixelScale = _resources.UiScale.Scale;
        _resources.UiSkin.Requests.SoftShadows = _surface.QualityInUse != GraphicsQuality.Low;
        GameFontSet hudFonts = _resources.ActiveHudFontSet;
        BitmapFont hudFont = hudFonts.Ui;
        Vector2? bgMouse = _state.Windows.HasOpen ? null : mouseScreenPos;

        _surface.LowHealth.Step(world, _animTime, _state.Windows.HasOpen, this.Settings.Display);
        _resources.GeometryBatch.Begin(screenProj);
        _vignette.DrawGeometry(
            _resources.GeometryBatch, world, viewportWidth, viewportHeight, _animTime, _surface.LowHealth.Alpha);
        _resources.GeometryBatch.End();

        HudWindowFrame windowFrame = new(
            world, _art, spriteBatch, _resources.GeometryBatch, _resources.UiSkin, hudFonts, screenProj, screenProj,
            viewportWidth, viewportHeight, this.Input.WindowPointer(mouseScreenPos), _animTime, TransitionAlpha: 1f,
            _surface.QualityInUse, this.Settings.Display.ReduceMotion);
        HudFrame frame = new(world, hudFonts, _resources.GeometryBatch, _resources.UiSkin, _art, _animTime, viewportWidth, viewportHeight, bgMouse, feedback, PlayerCanvasPos: playerCanvasPos, NightDepth: nightDepth, CameraZoom: cameraZoom);
        if (!_state.Windows.IsCovering)
        {
            // Hide the main HUD overlay whenever a modal is open (or still animating out) so the workspace fills the screen without clutter.
            this.DrawElements(_composition.MainHud, spriteBatch, screenProj, in frame);
            if (_chat.HasOverlay && !_state.IsBuildPaletteShown)
            {
                _chat.DrawMenuOverlay(spriteBatch, _resources.GeometryBatch, _resources.UiSkin, hudFont, in screenProj, viewportWidth, viewportHeight, hudFonts.Caption);
            }

            // The pointer is a background one, so a card never opens under the chat's menu.
            this.Hotbar.DrawCard(windowFrame with { Mouse = bgMouse });
        }

        // Pass 2 & 3: Active Modal Window & Floating Tooltip/Drag Layer.
        _modalLayer.Render(in windowFrame);

        // The death screen covers everything else while the player is dead (ADR-031). A rift's wait gives way to an open
        // window instead: the window stays on top and takes the clicks.
        bool covered = _state.Windows.IsCovering;
        HeroDown down = HeroDown.Of(_state.DeathPreview, world);
        if (down.Death is not null || (down.RiftWait > 0 && !covered))
        {
            HudFrame deathFrame = frame with
            {
                BackgroundMouse = mouseScreenPos,
                Death = down.Death,
                RespawnWait = down.RiftWait,
                RespawnPending = _state.DeathPreview is null && world.Death.IsRespawnPending,
            };
            this.DrawElements(_composition.DeathVeil, spriteBatch, screenProj, in deathFrame);
            this.DrawElements(_composition.DeathScreen, spriteBatch, screenProj, in deathFrame);
        }

        if (this.Input.FocusedRect is { } focused)
        {
            this.DrawFocusRing(in focused, in screenProj);
        }

        if (covered || down.IsDown)
        {
            this.DrawElements(_composition.CoveredNotices, spriteBatch, screenProj, in frame);
        }

        if (_connection.IsShown)
        {
            this.DrawElements(_composition.ConnectionBanner, spriteBatch, screenProj, in frame);
        }

        if (_modSync.IsShown)
        {
            this.DrawElements(_composition.ModAssetSyncBanner, spriteBatch, screenProj, in frame);
        }

        if (_townFlight.Remaining > 0f)
        {
            FlightRequest flight = new(_resources.Device, _art, world, spriteBatch, _resources.UiSkin, hudFont, screenProj, (windowWidth, windowHeight), (viewportWidth, viewportHeight))
            {
                Time = _animTime,
                Hour = world.AuthoritativeTimeHour ?? timeOfDayHour,
                Night = nightFactor,
                Rain = rainIntensity,
                Settings = new FlightSettings(this.Settings.Display.ReduceMotion, this.Settings.Display.ReduceFlashes, _surface.QualityInUse == GraphicsQuality.Low),
            };
            _townFlight.Draw(in flight, frameDt);
        }
    }

    // Keyboard focus is an ember ring just outside the control, over whichever window holds it.
    private void DrawFocusRing(in RectangleF rect, in Matrix4x4 screenProj)
    {
        const float Thickness = 2f;
        GeometryBatch batch = _resources.GeometryBatch;
        float x = rect.X - Thickness;
        float y = rect.Y - Thickness;
        float w = rect.Width + (Thickness * 2f);
        float h = rect.Height + (Thickness * 2f);
        batch.Begin(screenProj);
        batch.FillRectangle(new RectangleF(x, y, w, Thickness), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(x, rect.Bottom, w, Thickness), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(x, rect.Y, Thickness, h - (Thickness * 2f)), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(rect.Right, rect.Y, Thickness, h - (Thickness * 2f)), UiPalette.Ember);
        batch.End();
    }

    /// <summary>
    /// Draws <paramref name="elements"/> in three passes (skins, geometry, text). Every list goes through this one
    /// dispatcher, so whatever a <see cref="HudComposition"/> list names is exactly what reaches the screen.
    /// </summary>
    private void DrawElements(ReadOnlySpan<HudElementView> elements, SpriteBatch spriteBatch, Matrix4x4 screenProj, in HudFrame frame)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        HudElementPasses.DrawSkins(elements, spriteBatch, in frame);
        spriteBatch.End();

        _resources.GeometryBatch.Begin(screenProj);
        HudElementPasses.DrawGeometries(elements, in frame);
        _resources.GeometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        HudElementPasses.DrawTexts(elements, spriteBatch, in frame);
        spriteBatch.End();
    }

    /// <summary>Gets where the treasure tracker starts: at the foot of the right-hand column.</summary>
    public float GetTreasureTrackerTop(int viewportWidth) => _column.TreasureTrackerTop(viewportWidth);

    /// <summary>Gets where the toasts draw this frame: their right edge and top (tests).</summary>
    internal (float RightEdge, float Top) GetToastAnchor(IWorldReadModel world, int viewportWidth) => _toasts.Anchor(world, viewportWidth);

    /// <summary>Maps a window-pixel point and window size onto the UI-scale canvas.</summary>
    private (Vector2 Point, int Width, int Height) ToCanvas(Vector2 windowPoint, int windowWidth, int windowHeight) =>
        _resources.ToCanvas(windowPoint, windowWidth, windowHeight);

    /// <summary>Maps a window-pixel point and window width onto the canvas, with the window height last seen (width-only callers).</summary>
    private (Vector2 Point, int Width) ToCanvas(Vector2 windowPoint, int windowWidth) =>
        _resources.ToCanvas(windowPoint, windowWidth);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _exploration.Map.TrySave(force: true);
            _modIconCache.Dispose();
            _worldMap.Dispose();
            _minimap.Dispose();
            _townFlight.Dispose();
            _resources.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
