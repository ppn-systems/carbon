// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Chat;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.Hud.Minimap;
using Carbon.Desktop.Rendering.Hud.PlayerTrade;
using Carbon.Desktop.Rendering.Hud.Repair;
using Carbon.Desktop.Rendering.Hud.Social;
using Carbon.Desktop.Rendering.Hud.StatusEffects;
using Carbon.Desktop.Rendering.Hud.Trade;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.Water;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Screen-space MMORPG HUD facade composing single-responsibility RPG widgets
/// framed by <see cref="NineSliceUiSkin"/> + <see cref="UiPalette"/> in strict 3-pass Z order (SRP / ISP / DIP).
/// </summary>
public sealed class HudOverlayRenderer : IDisposable, IInventoryInputHud
{
    private readonly OxygenBarWidget _oxygenBar = new();
    private readonly HudResourceSet _resources;
    private readonly WorldExplorationTracker _exploration = new();
    private readonly HudModalRenderDispatch _modalDispatch;
    private readonly IVectorArtStore? _art;
    private readonly MonsterTargetWidget _targetWidget = new();
    private readonly RemoteEntityView[] _playerTargets = new RemoteEntityView[PlayerTargetWidget.MaxTargets];
    private int _playerTargetCount;
    private readonly MinimapRadarWidget _minimap;
    private readonly WorldMapModalWidget _worldMap;
    private readonly DayNightClockWidget _clock = new();
    private readonly HotbarWidget _hotbar = new();
    private readonly DeathScreenWidget _deathScreen = new();
    private readonly SkillBarWidget _skillBar = new();
    private readonly HudUiState _state;
    private readonly InventoryModalWidget _bagModal;
    private readonly CharacterSheetModalWidget _characterModal = new();
    private readonly CraftingModalWidget _craftModal = new();
    private readonly RepairModalWidget _repairWidget = new();
    private readonly ClassSkillsModalWidget _skillsModal = new();
    private readonly ForgeAnvilModalWidget _forgeModal = new();
    private readonly SettingsModalWidget _settingsModal = new();
    private readonly BuildPaletteWidget _buildPalette = new();
    private readonly ToastFeedWidget _toasts = new();
    private readonly StatusEffectStripWidget _statusStrip = new();
    private readonly DamageVignetteWidget _vignette = new();
    private readonly ChatPanelWidget _chat;
    private readonly SocialPanelWidget _social;

    private float _animTime;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="HudOverlayRenderer"/> class. GPU resources (geometry batch, fonts, UI
    /// skin) are created on first use, from the thread that renders, so construction needs no GL context.
    /// </summary>
    /// <param name="device">OpenGL graphics device the HUD renders with.</param>
    /// <param name="artRepository">Optional injected declarative vector-art repository (DIP).</param>
    /// <param name="state">Window state the scene owns and drives; a new one when <see langword="null"/>.</param>
    /// <param name="uiScale">The UI scale shared with the menus; a private one (from <see cref="Settings"/>) when <see langword="null"/>.</param>
    /// <param name="uiSettings">Optional HUD settings; loads persisted <c>settings.ini</c> when <see langword="null"/>.</param>
    public HudOverlayRenderer(
        IGraphicsDevice device,
        IVectorArtStore? artRepository = null,
        HudUiState? state = null,
        UiScaleState? uiScale = null,
        UiSettings? uiSettings = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        this.Settings = uiSettings ?? UiSettings.LoadOrDefault();
        bool ownsUi = uiScale is null;
        UiScaleState ui = uiScale ?? new UiScaleState(() => this.Settings.UiScaleChoice);
        ui.Choice = this.Settings.UiScaleChoice;
        _resources = new HudResourceSet(device, ui, ownsUi);
        _state = state ?? new HudUiState();
        _chat = new ChatPanelWidget(_state.Chat);
        _social = new SocialPanelWidget(_state.Social);
        _bagModal = new InventoryModalWidget(_state);
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault();
        _minimap = new MinimapRadarWidget(device);
        _worldMap = new WorldMapModalWidget(device);
        _modalDispatch = new HudModalRenderDispatch(
            _settingsModal,
            _bagModal,
            _characterModal,
            _craftModal,
            _skillsModal,
            _forgeModal,
            _repairWidget,
            _worldMap);
    }

    /// <summary>Gets the persisted client HUD &amp; display settings.</summary>
    public UiSettings Settings { get; }

    /// <summary>
    /// Gets the 1x font for world-space nameplates and floating combat text: they follow the camera zoom, not the UI
    /// scale. The HUD's own panels draw with the shared UI-scale font (<see cref="UiScale"/>).
    /// </summary>
    public BitmapFont Font => _resources.WorldFontSet.Ui;

    /// <summary>Gets the 1x <see cref="GameFontSet"/> for world-space overlays (boss nameplates, relic loot, damage numbers).</summary>
    public GameFontSet WorldFontSet => _resources.WorldFontSet;

    /// <summary>Gets the shared standardized 9-slice UI skin.</summary>
    public NineSliceUiSkin UiSkin => _resources.UiSkin;

    /// <summary>Returns the death screen's Return to Spawn button rectangle (ADR-031), in window pixels.</summary>
    public RectangleF GetRespawnButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathScreenWidget.GetRespawnButtonRect, viewportWidth, viewportHeight);

    /// <summary>Returns the death screen's in-place 1-Diamond revive button rectangle, in window pixels.</summary>
    public RectangleF GetReviveInPlaceButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathScreenWidget.GetReviveInPlaceButtonRect, viewportWidth, viewportHeight);

    private RectangleF MapCanvasRectToWindow(Func<int, int, RectangleF> rectProvider, int viewportWidth, int viewportHeight)
    {
        (_, viewportWidth, viewportHeight) = this.ToCanvas(Vector2.Zero, viewportWidth, viewportHeight);
        RectangleF canvas = rectProvider(viewportWidth, viewportHeight);
        float scale = _resources.UiScale.Scale;
        return new RectangleF(canvas.X * scale, canvas.Y * scale, canvas.Width * scale, canvas.Height * scale);
    }

    /// <summary>
    /// Gets the UI scale the HUD shares with the menus (docs/art/menu-ui.md rule 21). Every method here takes the mouse and
    /// the viewport in window pixels and maps them onto the scale's canvas itself.
    /// </summary>
    public UiScaleState UiScale => _resources.UiScale;

    /// <summary>Gets the window state this HUD draws (owned and driven by the scene, audit OOP-3).</summary>
    public HudUiState State => _state;

    /// <summary>Gets the persistent exploration &amp; waypoint pin archive (tests and diagnostics).</summary>
    internal ExploredMapArchive MapArchive => _exploration.Archive;

    /// <inheritdoc/>
    bool IInventoryInputHud.ShowPlayerModal
    {
        get => _state.ShowPlayerModal;
        set => _state.ShowPlayerModal = value;
    }

    /// <inheritdoc/>
    int IInventoryInputHud.CarriedInventorySlot
    {
        get => _state.CarriedInventorySlot;
        set => _state.CarriedInventorySlot = value;
    }

    /// <summary>Gets the inventory split/confirm dialog state (ADR-020).</summary>
    public InventoryDialogState InventoryDialog => _bagModal.Dialog;

    /// <summary>Gets the active page of the Settings modal (for tests).</summary>
    internal SettingsPage CurrentSettingsPage => _settingsModal.CurrentPage;

    /// <summary>Sets the audio output devices the Settings Audio page cycles through (ADR-057).</summary>
    public IReadOnlyList<string> AudioDevices
    {
        set => _settingsModal.AudioDevices = value;
    }

    /// <summary>Opens the Settings modal on <paramref name="page"/>.</summary>
    /// <param name="page">Settings page to show.</param>
    public void OpenSettings(SettingsPage page = SettingsPage.Menu)
    {
        _state.OpenSettings();
        _settingsModal.SelectTab(page);
    }

    /// <summary>Marks a terrain chunk for a minimap &amp; explored-map re-bake (forwarded from the session's dirty-chunk feed).</summary>
    public void InvalidateMinimapChunk(int chunkX, int chunkY)
    {
        _minimap.InvalidateChunk(chunkX, chunkY);
        _exploration.Archive.InvalidateChunk(chunkX, chunkY);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> clicks on the visible radar minimap.</summary>
    public bool TryHitTestMinimap(Vector2 mousePos, int viewportWidth)
    {
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        return _state.IsVisible && this.Settings.ShowMinimap && !_state.HasActiveModal && MinimapRadarWidget.ContainsPoint(mousePos, viewportWidth, _minimap.ColumnInset);
    }

    /// <summary>Drains pushed chat lines and advances the chat panel's idle fade (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    public void UpdateChat(IChatSession session, float frameDt, Vector2? mouseWindowPos, int windowWidth, int windowHeight)
    {
        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverHud = mouseWindowPos is not null && _state.IsVisible && !_state.HasActiveModal;
        _chat.Update(session, frameDt, mouseOverHud ? mouse : null, width, height);
    }

    /// <summary>Handles a left click on the chat panel; returns whether the panel used it (ADR-058).</summary>
    public bool HandleChatClick(IChatSession session, Vector2 mouseWindowPos, int windowWidth, int windowHeight, ISocialSession? social = null, IPlayerTradeSession? trade = null)
    {
        if (!_state.IsVisible || _state.HasActiveModal)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleClick(session, mouse, width, height, social, trade);
    }

    /// <summary>
    /// Takes the latest friends and guild (ADR-060): the Social panel's rows and hover, the chat name menu's guild entry,
    /// the dimmed Guild chat tab and the usable icons of the player target frame.
    /// </summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="selfName">The local character's name.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    public void UpdateSocial(ISocialSession social, string selfName, float frameDt, Vector2? mouseWindowPos, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(social);
        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverHud = mouseWindowPos is not null && _state.IsVisible && !_state.HasActiveModal;
        _social.Update(social, selfName, frameDt, mouseOverHud ? mouse : null, width, height);

        SocialSnapshot snapshot = social.Snapshot;
        _state.Chat.InGuild = snapshot.InGuild;
        _state.Chat.CanInviteToGuild = snapshot.MyRank >= GuildRank.Officer;
        _state.PlayerTargetActions = _playerTargetCount > 0
            ? PlayerTargetActions(snapshot, _playerTargets[0].Name ?? string.Empty, social.GetGuildTag(_playerTargets[0].Name ?? string.Empty))
            : PlayerTargetWidget.TradeOnly;
    }

    /// <summary>Handles a left click on the Social panel (ADR-060).</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    /// <returns><see langword="true"/> when the click was used.</returns>
    public bool HandleSocialClick(ISocialSession social, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(social);
        if (!_state.IsVisible || _state.HasActiveModal)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _social.HandleClick(social, _state.Chat, mouse, width, height);
    }

    /// <summary>
    /// Gets the player target frame icons the local player can use on <paramref name="targetName"/> (ADR-060): Trade and
    /// Whisper always, Add friend when not a friend yet, Invite to guild when the local rank may invite and the target is
    /// in no guild.
    /// </summary>
    /// <param name="snapshot">The local player's friends and guild.</param>
    /// <param name="targetName">The focused player.</param>
    /// <param name="targetTag">The focused player's guild tag (empty when in no guild).</param>
    /// <returns>Bit <c>i</c> enables <see cref="PlayerTargetWidget.Icons"/>[i].</returns>
    internal static int PlayerTargetActions(SocialSnapshot snapshot, string targetName, string targetTag)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        int mask = 0b0011;
        if (targetName.Length > 0 && !snapshot.IsFriend(targetName))
        {
            mask |= 0b0100;
        }

        bool member = false;
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            member |= string.Equals(snapshot.Members[i].Name, targetName, StringComparison.OrdinalIgnoreCase);
        }

        if (targetName.Length > 0 && snapshot.MyRank >= GuildRank.Officer && !member && targetTag.Length == 0)
        {
            mask |= 0b1000;
        }

        return mask;
    }

    /// <summary>Scrolls the Social panel's list when the wheel turns over it (ADR-060).</summary>
    public bool HandleSocialScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_state.IsVisible || _state.HasActiveModal)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _social.HandleScroll(slotDelta, mouse, width, height);
    }

    /// <summary>Scrolls the chat log when the wheel turns over it; returns whether it did (ADR-058).</summary>
    public bool HandleChatScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_state.IsVisible || _state.HasActiveModal)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleScroll(slotDelta, mouse, width, height);
    }

    /// <summary>Sends or runs the typed chat line (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance (for the World fee).</param>
    /// <param name="social">Friends and guilds, for <c>/friend</c>, <c>/gcreate</c> and the other social commands (ADR-060).</param>
    public void SubmitChat(IChatSession session, long diamonds, ISocialSession? social = null) => _chat.Submit(session, diamonds, social);

    /// <summary>Handles clicking the active HUD navigation banner: <c>[X]</c> stops navigation; the banner body centers the World Map on the target.</summary>
    public bool TryHandleMinimapNavigationBannerClick(IWorldReadModel world, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        if (!_state.IsVisible || _state.HasActiveModal || !_exploration.Archive.TryGetActiveTarget(out MapNavigationTarget target))
        {
            return false;
        }

        if (MinimapRadarWidget.GetNavigationCloseRect(viewportWidth, this.Settings.ShowMinimap).Contains(mousePos))
        {
            _exploration.Archive.ClearActiveNavigation();
            return true;
        }

        if (MinimapRadarWidget.GetNavigationBannerRect(viewportWidth, this.Settings.ShowMinimap).Contains(mousePos))
        {
            this.OpenWorldMapModal(world);
            _state.WorldMap.CenterOnTile(target.TileX, target.TileY);
            return true;
        }

        return false;
    }

    /// <summary>Updates chunk exploration history, last-death capture, arrival checks, and async disk save.</summary>
    public void UpdateExploration(IWorldReadModel world, float frameDt) =>
        _exploration.UpdateExploration(world, _art, _toasts, frameDt);

    /// <summary>Opens the expanded World Map modal centered on the local player.</summary>
    public void OpenWorldMapModal(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _state.CloseAllModals();
        _exploration.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        if (world.IsReady)
        {
            _exploration.Archive.RecordAroundPlayer(world.ChunkWorld, _art, world.LocalPlayerInterpolatedPosition, 0f);
            float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
            Vector2 pt = world.LocalPlayerInterpolatedPosition / tileSize;
            _state.WorldMap.CenterOnTile(pt.X, pt.Y);
        }

        _state.ShowWorldMapModal = true;
    }

    /// <summary>Processes mouse clicks and drag-panning inside the World Map modal.</summary>
    public bool HandleWorldMapInput(
        IWorldReadModel world,
        Vector2 mousePos,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_state.IsVisible || !_state.ShowWorldMapModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_worldMap.HandleInput(mousePos, leftClickPressed, leftMouseDown, rightClickPressed, _state.WorldMap, _exploration.Archive, world, viewportWidth, viewportHeight))
        {
            _state.ShowWorldMapModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Handles scroll-wheel zooming or pin-list scrolling inside the World Map modal.</summary>
    public bool HandleWorldMapScroll(int delta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsVisible || !_state.ShowWorldMapModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return WorldMapModalWidget.HandleScrollWheel(delta, mousePos, _state.WorldMap, _exploration.Archive, viewportWidth, viewportHeight);
    }

    /// <summary>Appends a typed character to the World Map pin-name editor.</summary>
    public bool AppendWorldMapPinChar(char ch)
    {
        if (!_state.IsWorldMapInputCapturingText || !_state.WorldMap.AppendChar(ch))
        {
            return false;
        }

        WorldMapModalWidget.SyncDraftNameLive(_state.WorldMap, _exploration.Archive);
        return true;
    }

    /// <summary>Removes one character from the World Map pin-name editor.</summary>
    public bool BackspaceWorldMapPinName()
    {
        if (!_state.IsWorldMapInputCapturingText || !_state.WorldMap.Backspace())
        {
            return false;
        }

        WorldMapModalWidget.SyncDraftNameLive(_state.WorldMap, _exploration.Archive);
        return true;
    }

    /// <summary>Commits the active World Map pin name draft and leaves text focus.</summary>
    public void ConfirmWorldMapPinName()
    {
        WorldMapModalWidget.CommitOrRevertDraftName(_state.WorldMap, _exploration.Archive);
        _state.WorldMap.IsEditingPinName = false;
    }

    /// <summary>Zooms the minimap when the cursor is over it; returns whether the wheel was consumed.</summary>
    /// <param name="mousePos">Cursor position.</param>
    /// <param name="steps">Positive to zoom in.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    public bool TryZoomMinimap(Vector2 mousePos, int steps, int viewportWidth)
    {
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        return _state.IsVisible && this.Settings.ShowMinimap && !_state.HasActiveModal && _minimap.TryZoom(mousePos, steps, viewportWidth);
    }

    /// <summary>Queues a brief fading notification toast on the right edge of the HUD.</summary>
    public void PushNotification(string message) => _toasts.Push(message);

    /// <summary>Scrolls the Crafting Workshop recipe list up or down.</summary>
    public void ScrollCrafting(int delta) => _craftModal.Scroll(delta);

    /// <summary>Gets the forge hammer animation (outcome VFX and SFX cues, ADR-020).</summary>
    public ForgeEnhancementVfx ForgeVfx => _forgeModal.Vfx;

    /// <summary>Returns the protection scroll picked in the forge window for the selected item (<c>0</c> for none).</summary>
    public ushort ResolveForgeProtection(IWorldReadModel world) => _forgeModal.ResolveProtection(world);

    /// <summary>Scrolls the Blacksmith Forge Anvil gear list up or down.</summary>
    public void ScrollForge(int delta) => _forgeModal.Scroll(delta);

    /// <summary>Scrolls the active trader's stock list up or down.</summary>
    public void ScrollTradeStock(int delta, int totalItems)
    {
        int maxScroll = Math.Max(0, totalItems - TradeModalWidget.MaxStockRows);
        _state.TradeStockScrollOffset = Math.Clamp(_state.TradeStockScrollOffset + delta, 0, maxScroll);
    }

    private bool IsBuildPaletteVisible => _state.BuildPalette.IsOpen && !_state.HasActiveModal;

    /// <summary>Hit-tests screen-space pointer coordinates against the 9 hotbar slots.</summary>
    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _state.IsVisible && !this.IsBuildPaletteVisible && viewportWidth > 0 && viewportHeight > 0 &&
            _hotbar.TryHitTestHotbar(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> lies inside the open Architect Build Palette.</summary>
    public bool IsOverBuildPalette(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && !_state.HasActiveModal &&
            _buildPalette.ContainsPoint(mousePos, _state.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests and applies clicks inside the Architect Build Palette.</summary>
    public bool TryHandleBuildPaletteClick(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && !_state.HasActiveModal &&
            _buildPalette.TryHandleClick(mousePos, world, _state.BuildPalette, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests clicks inside the Crafting window.</summary>
    public bool TryHandleCraftingClick(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out ushort craftRecipeId,
        out ushort craftQuantity)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        craftRecipeId = 0;
        craftQuantity = 0;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Crafting && viewportWidth > 0 && viewportHeight > 0 &&
            _craftModal.TryHandleClick(mousePos, world, viewportWidth, viewportHeight, out craftRecipeId, out craftQuantity);
    }

    /// <summary>Steps back inside the Pause/Options hierarchy on Escape; returns false when the root menu should close.</summary>
    public bool HandleSettingsEscape() => _settingsModal.HandleEscape();

    /// <summary>Hit-tests clicks inside the System Settings &amp; Controls modal.</summary>
    public SettingsModalAction HandleSettingsClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        SettingsModalAction action = _state.IsVisible && _state.ShowSettingsModal && viewportWidth > 0 && viewportHeight > 0
            ? _settingsModal.HandleClick(mousePos, this.Settings, viewportWidth, viewportHeight)
            : SettingsModalAction.None;
        _resources.UiScale.Choice = this.Settings.UiScaleChoice; // a new UI scale applies at once, in the world and back in the menus
        return action;
    }

    /// <summary>Hit-tests unlock/rank-up buttons inside the Class Skills tab.</summary>
    public bool TryHitTestSkillUpgrade(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        skillId = 0;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _skillsModal.TryHitTestUpgradeButton(world, mousePos, viewportWidth, viewportHeight, out skillId);
    }

    /// <summary>Handles skill selection or active bar slot assignment inside the Skills modal (ADR-048).</summary>
    public bool TryHandleSkillBarAssignment(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        bool isRightClick,
        out byte slotIndex,
        out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        skillId = 0;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _skillsModal.TryHandleBarAssignmentClick(world, mousePos, viewportWidth, viewportHeight, isRightClick, out slotIndex, out skillId);
    }

    /// <summary>Hit-tests the header <c>Back to Inventory</c> button inside the Character Info modal.</summary>
    public bool TryHitTestCharacterBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the header <c>Back to Inventory</c> button inside the Class Skills modal.</summary>
    public bool TryHitTestSkillsBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _skillsModal.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests <c>+</c> attribute allocation buttons inside the Character Info tab.</summary>
    public bool TryHitTestCharacterStatPlus(Vector2 mousePos, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        attribute = PrimaryAttributeId.Vitality;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestStatPlusButton(mousePos, viewportWidth, viewportHeight, out attribute);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> hits the close button of whichever modal is open.</summary>
    public bool TryHitTestModalCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        return _modalDispatch.TryHitTestCloseButton(_state, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> falls inside the currently open modal window (including top tabs).</summary>
    public bool IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        return _modalDispatch.IsPointInActiveModal(_state, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests screen-space coordinates against the 5-slot active skill bar above vitals.</summary>
    public bool TryHitTestSkill(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        skillId = 0;
        return _state.IsVisible && viewportWidth > 0 && viewportHeight > 0 &&
            this.PrepareSkillBar(viewportWidth) &&
            _skillBar.TryHitTestSkill(world, mousePos, viewportWidth, viewportHeight, out skillId, hideBar: this.IsBuildPaletteVisible);
    }

    /// <summary>Gets the window-pixel centre of inventory slot <paramref name="slotIndex"/> (screenshot previews).</summary>
    public Vector2 GetInventorySlotCenter(int slotIndex, int viewportWidth, int viewportHeight)
    {
        (_, viewportWidth, viewportHeight) = this.ToCanvas(Vector2.Zero, viewportWidth, viewportHeight);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF rect = InventoryModalWidget.GetSlotRectForTesting(in layout, slotIndex);
        return _resources.UiScale.ToWindow(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)));
    }

    /// <summary>Hit-tests the inventory dialog's buttons.</summary>
    public InventoryDialogButton HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _bagModal.HitTestDialog(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Potentials popup button.</summary>
    public bool TryHitTestInventoryCharacterDetailsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Inventory &&
            _bagModal.TryHitTestCharacterDetailsButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Skills popup button.</summary>
    public bool TryHitTestInventorySkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Inventory &&
            _bagModal.TryHitTestSkillsButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests screen-space coordinates against any of the 42 slots in the Inventory tab.</summary>
    public bool TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Inventory && viewportWidth > 0 && viewportHeight > 0 &&
            _bagModal.TryHitTestSlot(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }

    /// <summary>Hit-tests gear row selection inside the Blacksmith Forge Anvil modal.</summary>
    public bool TrySelectForgeGear(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _forgeModal.TrySelectGearAt(mousePos, world, viewportWidth, viewportHeight);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> hits the Forge Enhance action button inside the Forge Anvil modal.</summary>
    public bool TryHitTestForgeAnvilButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _forgeModal.TryHitTestForgeButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>
    /// Routes a click to the forge window's Enchant tab (ADR-052). Returns whether it was consumed; <paramref name="request"/>
    /// is the action to send when the player pressed the action button on a valid action.
    /// </summary>
    public bool TryHandleForgeEnchantClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out EnchantRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _forgeModal.TryHandleEnchantClick(mousePos, world, viewportWidth, viewportHeight, out request);
    }

    /// <summary>Starts the Enchant tab's weaving effect after a request was sent.</summary>
    public void BeginEnchantPending() => _forgeModal.Enchanting.BeginPending();

    /// <summary>Gets or sets a value indicating whether the forge window shows its Enchant tab (ADR-052).</summary>
    public bool ForgeEnchantMode
    {
        get => _forgeModal.EnchantMode;
        set => _forgeModal.EnchantMode = value;
    }

    /// <summary>Shows an Enchant tab result without a server (screenshot previews).</summary>
    public void PreviewEnchantResult(EnchantResultView result) => _forgeModal.Enchanting.Preview(result);

    /// <summary>Picks a scroll choice on the Enchant tab (screenshot previews).</summary>
    public void PickEnchantScroll(int choice) => _forgeModal.Enchanting.Pick(choice);

    /// <summary>Resolves the selected upgradable gear slot inside the Forge Anvil modal.</summary>
    public int ResolveForgeTargetSlot(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _forgeModal.ResolveTargetSlot(world);
    }

    /// <summary>Gets a value indicating whether the status effect details panel is open (ADR-029).</summary>
    public bool IsStatusEffectDetailsOpen => _statusStrip.IsPanelOpen;

    /// <summary>
    /// Routes a left click to the top-right status strip: an icon opens its details, and any click closes an open panel.
    /// </summary>
    /// <returns>Whether the strip consumed the click.</returns>
    public bool TryHandleStatusStripClick(IWorldReadModel world, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mouseScreenPos, viewportWidth) = this.ToCanvas(mouseScreenPos, viewportWidth);
        _statusStrip.ShowMinimap = this.Settings.ShowMinimap;
        return _statusStrip.HandleClick(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Gets whether <paramref name="mouseScreenPos"/> is over a status icon or the open details panel.</summary>
    public bool IsOverStatusStrip(IWorldReadModel world, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mouseScreenPos, viewportWidth) = this.ToCanvas(mouseScreenPos, viewportWidth);
        _statusStrip.ShowMinimap = this.Settings.ShowMinimap;
        return _statusStrip.IsOver(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Closes the status effect details panel; returns whether it was open (Esc).</summary>
    public bool CloseStatusEffectDetails() => _statusStrip.Close();

    /// <summary>Gets the screen centre of status icon <paramref name="index"/> (screenshot previews).</summary>
    public Vector2 GetStatusIconCenter(int index, int viewportWidth)
    {
        (_, viewportWidth) = this.ToCanvas(Vector2.Zero, viewportWidth);
        RectangleF icon = StatusEffectStripLayout.Icon(index, viewportWidth, this.Settings.ShowMinimap, _minimap.ColumnInset);
        return _resources.UiScale.ToWindow(new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)));
    }

    /// <summary>Opens the details of <paramref name="effectId"/> (screenshot previews).</summary>
    public void OpenStatusEffectDetails(ushort effectId) => _statusStrip.Open(effectId);

    // ADR-059: while a trade request shows, its notice takes the slot above the minimap and the column moves down.
    private void ApplyColumnInset()
    {
        float inset = _state.TradeInvite is not null ? TradeInviteWidget.ColumnInset : 0f;
        _minimap.ColumnInset = inset;
        _clock.ColumnInset = inset;
        _statusStrip.ColumnInset = inset;
    }

    /// <summary>Renders all screen-space RPG HUD widgets and active modals in strict 3-pass Z order.</summary>
    public void Render(
        IWorldReadModel world,
        SpriteBatch spriteBatch,
        int windowWidth,
        int windowHeight,
        float frameDt,
        Vector2? mouseWindowPos = null,
        CombatFeedbackTracker? feedback = null,
        Vector2? aimedWorldPos = null,
        Vector2? playerWindowPos = null,
        float timeOfDayHour = 12f,
        float nightFactor = 0f,
        float rainIntensity = 0f)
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

        _animTime += frameDt;
        _forgeModal.Update(frameDt, world);
        _toasts.Step(frameDt);
        _exploration.TrackWorldTransition(world);

        _resources.EnsureReady();
        _resources.ReloadFontIfLanguageChanged();
        _targetWidget.UpdateTarget(world, feedback, aimedWorldPos);
        _playerTargetCount = PlayerTargetWidget.Resolve(world, _state.PlayerTargets, _playerTargets);
        _state.FrameTime = DateTimeOffset.UtcNow;
        this.ApplyColumnInset();

        _state.StepModalTransition(frameDt);
        Matrix4x4 screenProj = ScreenProjection.TopLeft(windowWidth / _resources.UiScale.Scale, windowHeight / _resources.UiScale.Scale);
        _resources.UiSkin.PixelScale = _resources.UiScale.Scale;
        GameFontSet hudFonts = _resources.ActiveHudFontSet;
        BitmapFont hudFont = hudFonts.Ui;
        Vector2? bgMouse = _state.HasActiveModal ? null : mouseScreenPos;
        // The death screen goes on top (ADR-031): while dead the strip draws nothing and takes no clicks.
        _statusStrip.IsSuppressed = (_state.DeathPreview ?? world.LocalDeath) is not null;
        _statusStrip.ShowMinimap = this.Settings.ShowMinimap;
        _statusStrip.Prepare(world, hudFont, bgMouse, viewportWidth);
        _ = this.PrepareSkillBar(viewportWidth); // After the strip: the skill bar starts under its last row.

        _resources.GeometryBatch.Begin(screenProj);
        _vignette.DrawGeometry(_resources.GeometryBatch, world, viewportWidth, viewportHeight, _animTime);
        _resources.GeometryBatch.End();

        HudFrame frame = new(world, hudFonts, viewportWidth, viewportHeight, bgMouse, feedback, PlayerCanvasPos: playerCanvasPos);
        if (!_state.HasActiveModal && !_state.ModalTransition.IsVisible)
        {
            // Hide the main HUD overlay whenever a modal is open (or still animating out) so the workspace fills the screen without clutter.
            this.DrawElements(HudComposition.MainHud, spriteBatch, screenProj, in frame);
        }

        // Pass 2 & 3: Active Modal Window & Floating Tooltip/Drag Layer.
        // The panel scales about the canvas centre during open/close; the scrim stays full-screen and its alpha follows the transition.
        ModalTransition transition = _state.ModalTransition;
        float canvasWidth = windowWidth / _resources.UiScale.Scale;
        float canvasHeight = windowHeight / _resources.UiScale.Scale;
        Matrix4x4 panelProj = Matrix4x4.CreateScale(transition.Scale, transition.Scale, 1f, new Vector3(canvasWidth * 0.5f, canvasHeight * 0.5f, 0f)) * screenProj;
        _modalDispatch.RenderActiveModal(
            _state,
            this.Settings,
            world,
            _art,
            _exploration.Archive,
            spriteBatch,
            _resources.GeometryBatch,
            _resources.UiSkin,
            hudFonts,
            in screenProj,
            in panelProj,
            viewportWidth,
            viewportHeight,
            mouseScreenPos,
            _animTime);

        // The death screen covers everything else while the player is dead (ADR-031).
        if ((_state.DeathPreview ?? world.LocalDeath) is DeathView death)
        {
            HudFrame deathFrame = frame with
            {
                BackgroundMouse = mouseScreenPos,
                Death = death,
                RespawnPending = _state.DeathPreview is null && world.IsRespawnPending,
            };
            this.DrawElements(HudComposition.DeathVeil, spriteBatch, screenProj, in deathFrame);
            this.DrawElements(HudComposition.DeathScreen, spriteBatch, screenProj, in deathFrame);
        }

        if (_exploration.AirshipFlightRemaining > 0f)
        {
            World.AirshipFlightCutscene.Render(
                _resources.GeometryBatch,
                spriteBatch,
                hudFont,
                screenProj,
                viewportWidth,
                viewportHeight,
                _exploration.AirshipFlightRemaining,
                _exploration.AirshipFlightAscending,
                _animTime,
                world.AuthoritativeTimeHour ?? timeOfDayHour,
                nightFactor,
                rainIntensity);
            _exploration.StepCutscene(frameDt);
        }
    }

    /// <summary>
    /// Draws <paramref name="elements"/> in three passes (skins, geometry, text). Every list goes through this one
    /// dispatcher, so whatever a <see cref="HudComposition"/> list names is exactly what reaches the screen.
    /// </summary>
    private void DrawElements(ReadOnlySpan<HudElement> elements, SpriteBatch spriteBatch, Matrix4x4 screenProj, in HudFrame frame)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        for (int i = 0; i < elements.Length; i++)
        {
            this.DrawElementSkin(elements[i], spriteBatch, in frame);
        }

        spriteBatch.End();

        int hoveredSlot = -1;
        ushort hoveredSkill = 0;
        _resources.GeometryBatch.Begin(screenProj);
        for (int i = 0; i < elements.Length; i++)
        {
            this.DrawElementGeometry(elements[i], in frame, ref hoveredSlot, ref hoveredSkill);
        }

        _resources.GeometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        for (int i = 0; i < elements.Length; i++)
        {
            this.DrawElementText(elements[i], spriteBatch, in frame, hoveredSlot, hoveredSkill);
        }

        spriteBatch.End();
    }

    private void DrawElementSkin(HudElement element, SpriteBatch spriteBatch, in HudFrame f)
    {
        switch (element)
        {
            case HudElement.TargetFrame:
                _targetWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth);
                break;
            case HudElement.PlayerTargetFrame:
                PlayerTargetWidget.DrawSkin(spriteBatch, _resources.UiSkin, _playerTargets.AsSpan(0, _playerTargetCount), f.BackgroundMouse, _state.PlayerTargetActions);
                break;
            case HudElement.TradeInvite:
                if (_state.TradeInvite is not null)
                {
                    TradeInviteWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, f.BackgroundMouse);
                }

                break;
            case HudElement.Clock:
                _clock.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, this.Settings.ShowMinimap, f.World.AuthoritativeTimeHour, f.World.AuthoritativeIsNight);
                break;
            case HudElement.Minimap:
                if (this.Settings.ShowMinimap)
                {
                    _minimap.DrawSkin(spriteBatch, _resources.UiSkin, f.World, _art, f.ViewportWidth);
                }

                MinimapRadarWidget.DrawNavigationBannerSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, this.Settings.ShowMinimap, _exploration.Archive);
                break;
            case HudElement.Hotbar:
                _hotbar.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth, f.ViewportHeight, hideHotbarSlots: this.IsBuildPaletteVisible);
                break;
            case HudElement.BuildPalette:
                if (!_state.HasActiveModal)
                {
                    _buildPalette.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.World, _state.BuildPalette, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse);
                }

                break;
            case HudElement.SkillBar:
                _skillBar.KeyLabels = this.Settings.SkillKeybinds;
                _skillBar.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth, f.ViewportHeight, hideBar: this.IsBuildPaletteVisible);
                break;
            case HudElement.Toasts:
                _toasts.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth, HudLayout.GetToastTop(f.ViewportWidth, this.Settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset));
                break;
            case HudElement.StatusEffects:
                _statusStrip.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth);
                break;
            case HudElement.DeathScreen:
                DeathScreenWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.RespawnPending, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.World.LocalPlayerDiamonds);
                break;
            case HudElement.InteractPrompt:
                if (!_state.HasActiveModal && _state.InteractPrompt is InteractionPrompt prompt)
                {
                    InteractionPrompt onCanvas = prompt with { ScreenAnchor = _resources.UiScale.ToCanvas(prompt.ScreenAnchor) };
                    InteractionPromptWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, in onCanvas);
                }

                break;
            case HudElement.Social:
                _social.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.Chat:
                _chat.DrawSkin(spriteBatch, _resources.UiSkin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.DeathVeil:
            case HudElement.UnderwaterVeil:
            case HudElement.OxygenBar:
            default:
                break;
        }
    }

    private void DrawElementGeometry(HudElement element, in HudFrame f, ref int hoveredSlot, ref ushort hoveredSkill)
    {
        switch (element)
        {
            case HudElement.TargetFrame:
                _targetWidget.DrawGeometry(_resources.GeometryBatch, _art, f.ViewportWidth, _animTime);
                break;
            case HudElement.PlayerTargetFrame:
                PlayerTargetWidget.DrawGeometry(_resources.GeometryBatch, _playerTargets.AsSpan(0, _playerTargetCount), _state.PlayerTargetActions);
                break;
            case HudElement.TradeInvite:
                if (_state.TradeInvite is PlayerTradeInviteView inviteGeometry)
                {
                    TradeInviteWidget.DrawGeometry(_resources.GeometryBatch, f.ViewportWidth, inviteGeometry, _state.FrameTime);
                }

                break;
            case HudElement.Clock:
                _clock.DrawGeometry(_resources.GeometryBatch, f.ViewportWidth, this.Settings.ShowMinimap, f.World.AuthoritativeTimeHour, f.World.AuthoritativeIsNight);
                break;
            case HudElement.Minimap:
                if (this.Settings.ShowMinimap)
                {
                    _minimap.DrawGeometry(_resources.GeometryBatch, f.World, f.World, f.World.LockedTargetNetworkId, _art, f.ViewportWidth, _exploration.Archive, _animTime);
                }

                MinimapRadarWidget.DrawNavigationOverlayGeometry(_resources.GeometryBatch, f.World, _exploration.Archive, f.ViewportWidth, this.Settings.ShowMinimap, _animTime, f.PlayerCanvasPos);
                break;
            case HudElement.Hotbar:
                hoveredSlot = _hotbar.DrawGeometry(_resources.GeometryBatch, f.World, f.World, _art, f.Feedback, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, _animTime, hideHotbarSlots: this.IsBuildPaletteVisible, quality: this.Settings.EffectiveGraphicsQuality);
                break;
            case HudElement.BuildPalette:
                if (!_state.HasActiveModal)
                {
                    _buildPalette.DrawGeometry(_resources.GeometryBatch, f.World, f.World, _art, _state.BuildPalette, f.ViewportWidth, f.ViewportHeight);
                }

                break;
            case HudElement.SkillBar:
                hoveredSkill = _skillBar.DrawGeometry(_resources.GeometryBatch, f.World, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, hideBar: this.IsBuildPaletteVisible);
                break;
            case HudElement.StatusEffects:
                _statusStrip.DrawGeometry(_resources.GeometryBatch, f.World, _art, f.ViewportWidth);
                break;
            case HudElement.DeathVeil:
                DeathScreenWidget.DrawVeil(_resources.GeometryBatch, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.UnderwaterVeil:
                WaterView water = f.World.LocalWater;
                UnderwaterLook look = UnderwaterLook.For(in water);
                UnderwaterFilterWidget.DrawGeometry(_resources.GeometryBatch, in look, f.ViewportWidth, f.ViewportHeight, _animTime);
                break;
            case HudElement.OxygenBar:
                WaterView breath = f.World.LocalWater;
                OxygenBarWidget.DrawGeometry(_resources.GeometryBatch, in breath, f.ViewportWidth, f.ViewportHeight, _animTime);
                break;
            case HudElement.Chat:
                _chat.DrawGeometry(_resources.GeometryBatch, _art, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.Social:
                _social.DrawGeometry(_resources.GeometryBatch, _art, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.Toasts:
            case HudElement.DeathScreen:
            case HudElement.InteractPrompt:
            default:
                break;
        }
    }

    private void DrawElementText(HudElement element, SpriteBatch spriteBatch, in HudFrame f, int hoveredSlot, ushort hoveredSkill)
    {
        switch (element)
        {
            case HudElement.TargetFrame:
                _targetWidget.DrawText(spriteBatch, f.Fonts, _art, f.ViewportWidth);
                break;
            case HudElement.PlayerTargetFrame:
                PlayerTargetWidget.DrawText(spriteBatch, _resources.UiSkin, f.Fonts.Ui, _playerTargets.AsSpan(0, _playerTargetCount), f.BackgroundMouse, _state.PlayerTargetActions);
                break;
            case HudElement.TradeInvite:
                if (_state.TradeInvite is PlayerTradeInviteView inviteText)
                {
                    TradeInviteWidget.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, inviteText, _state.FrameTime);
                }

                break;
            case HudElement.Clock:
                _clock.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, this.Settings.ShowMinimap, f.World.AuthoritativeTimeHour, f.World.AuthoritativeIsNight);
                break;
            case HudElement.Minimap:
                if (this.Settings.ShowMinimap)
                {
                    _minimap.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth);
                }

                MinimapRadarWidget.DrawNavigationBannerText(spriteBatch, f.Fonts, f.World, _exploration.Archive, f.ViewportWidth, this.Settings.ShowMinimap);
                break;
            case HudElement.Hotbar:
                _hotbar.DrawText(spriteBatch, f.Fonts, f.World, f.World, f.ViewportWidth, f.ViewportHeight, hoveredSlot, hideHotbarSlots: this.IsBuildPaletteVisible);
                break;
            case HudElement.BuildPalette:
                if (!_state.HasActiveModal)
                {
                    _buildPalette.DrawText(spriteBatch, f.Fonts.Ui, f.World, f.World, _state.BuildPalette, f.ViewportWidth, f.ViewportHeight);
                }

                break;
            case HudElement.SkillBar:
                _skillBar.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, hoveredSkill, hideBar: this.IsBuildPaletteVisible);
                break;
            case HudElement.Toasts:
                _toasts.DrawText(spriteBatch, f.Fonts.Numeric, f.ViewportWidth, HudLayout.GetToastTop(f.ViewportWidth, this.Settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset));
                break;
            case HudElement.InteractPrompt:
                if (!_state.HasActiveModal && _state.InteractPrompt is InteractionPrompt prompt)
                {
                    InteractionPrompt onCanvas = prompt with { ScreenAnchor = _resources.UiScale.ToCanvas(prompt.ScreenAnchor) };
                    InteractionPromptWidget.DrawText(spriteBatch, f.Fonts.Ui, in onCanvas);
                }

                break;
            case HudElement.StatusEffects:
                _statusStrip.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth);
                break;
            case HudElement.DeathScreen when f.Death is DeathView death:
                _deathScreen.DrawText(spriteBatch, f.Fonts.Ui, in death, f.RespawnPending, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
                break;
            case HudElement.OxygenBar:
                WaterView breath = f.World.LocalWater;
                _oxygenBar.DrawText(spriteBatch, f.Fonts.Ui, in breath, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.Chat:
                _chat.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
                break;
            case HudElement.Social:
                _social.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight);
                break;
            case HudElement.DeathVeil:
            case HudElement.DeathScreen:
            case HudElement.UnderwaterVeil:
            default:
                break;
        }
    }

    /// <summary>Per-frame inputs shared by every element of a draw list.</summary>
    private readonly record struct HudFrame(
        IWorldReadModel World,
        GameFontSet Fonts,
        int ViewportWidth,
        int ViewportHeight,
        Vector2? BackgroundMouse,
        CombatFeedbackTracker? Feedback,
        DeathView? Death = null,
        bool RespawnPending = false,
        Vector2? PlayerCanvasPos = null)
    {
        public BitmapFont Font => this.Fonts.Ui;
    }

    /// <summary>Maps a window-pixel point and window size onto the UI-scale canvas.</summary>
    private (Vector2 Point, int Width, int Height) ToCanvas(Vector2 windowPoint, int windowWidth, int windowHeight) =>
        _resources.ToCanvas(windowPoint, windowWidth, windowHeight);

    /// <summary>Maps a window-pixel point and window width onto the canvas, with the window height last seen (width-only callers).</summary>
    private (Vector2 Point, int Width) ToCanvas(Vector2 windowPoint, int windowWidth) =>
        _resources.ToCanvas(windowPoint, windowWidth);

    /// <summary>Keeps the skill bar under the minimap/clock column and the status strip (<see cref="HudLayout"/>); always returns <see langword="true"/>.</summary>
    private bool PrepareSkillBar(int viewportWidth)
    {
        _skillBar.MinTop = HudLayout.GetSkillBarMinTop(viewportWidth, this.Settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset);
        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _exploration.Archive.TrySave(force: true);
            _worldMap.Dispose();
            _minimap.Dispose();
            _resources.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
