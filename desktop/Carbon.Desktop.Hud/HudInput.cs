// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Build;

namespace Carbon.Desktop.Hud;

/// <summary>
/// The HUD's pointer and keyboard entry points: hit-tests, clicks, scrolls and text input over the same widget instances
/// <see cref="HudOverlayRenderer"/> draws. Every method takes the mouse and the viewport in window pixels and maps them
/// onto the UI-scale canvas itself, and answers only while the HUD (and, where it applies, the right window) is shown.
/// Built by the renderer and reached through <see cref="HudOverlayRenderer.Input"/>.
/// </summary>
public sealed partial class HudInput
{
    private readonly HudUiState _state;
    private readonly UiSettings _settings;
    private readonly HudResourceSet _resources;
    private IVectorArtLibrary? _art;
    private readonly WorldExplorationTracker _exploration;
    private readonly HudModalDispatcher _modalDispatch;
    private readonly MinimapRadarWidget _minimap;
    private readonly WorldMapModalWidget _worldMap;
    private readonly HotbarWidget _hotbar;
    private readonly SkillBarWidget _skillBar;
    private readonly InventoryModalWidget _bagModal;
    private readonly CharacterSheetModalWidget _characterModal;
    private readonly CraftingModalWidget _craftModal;
    private readonly ClassSkillsModalWidget _skillsModal;
    private readonly ForgeAnvilModalWidget _forgeModal;
    private readonly SettingsModalWidget _settingsModal;
    private readonly BuildPaletteWidget _buildPalette;
    private readonly StatusEffectStripWidget _statusStrip;
    private readonly ChatPanelWidget _chat;
    private readonly SocialModalWidget _social;

    internal HudInput(
        HudUiState state,
        UiSettings settings,
        HudResourceSet resources,
        IVectorArtLibrary? art,
        WorldExplorationTracker exploration,
        HudModalDispatcher modalDispatch,
        MinimapRadarWidget minimap,
        WorldMapModalWidget worldMap,
        HotbarWidget hotbar,
        SkillBarWidget skillBar,
        InventoryModalWidget bagModal,
        CharacterSheetModalWidget characterModal,
        CraftingModalWidget craftModal,
        ClassSkillsModalWidget skillsModal,
        ForgeAnvilModalWidget forgeModal,
        SettingsModalWidget settingsModal,
        BuildPaletteWidget buildPalette,
        StatusEffectStripWidget statusStrip,
        ChatPanelWidget chat,
        SocialModalWidget social)
    {
        _state = state;
        _settings = settings;
        _resources = resources;
        _art = art;
        _exploration = exploration;
        _modalDispatch = modalDispatch;
        _minimap = minimap;
        _worldMap = worldMap;
        _hotbar = hotbar;
        _skillBar = skillBar;
        _bagModal = bagModal;
        _characterModal = characterModal;
        _craftModal = craftModal;
        _skillsModal = skillsModal;
        _forgeModal = forgeModal;
        _settingsModal = settingsModal;
        _buildPalette = buildPalette;
        _statusStrip = statusStrip;
        _chat = chat;
        _social = social;
    }

    private bool IsBuildPaletteVisible => _state.IsBuildPaletteShown;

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

    /// <summary>Returns whether <paramref name="mousePos"/> clicks on the visible radar minimap.</summary>
    public bool TryHitTestMinimap(Vector2 mousePos, int viewportWidth)
    {
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        return _state.IsVisible && _settings.ShowMinimap && !_state.HasActiveModal && MinimapRadarWidget.ContainsPoint(mousePos, viewportWidth, _minimap.ColumnInset);
    }

    /// <summary>Handles a left click on the chat panel; returns whether the panel used it (ADR-058).</summary>
    public bool HandleChatClick(IChatSession session, Vector2 mouseWindowPos, int windowWidth, int windowHeight, ISocialSession? social = null, IPlayerTradeSession? trade = null)
    {
        if (!_state.IsVisible || _state.HasActiveModal || this.IsBuildPaletteVisible)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleClick(session, mouse, width, height, social, trade);
    }

    /// <summary>Handles a left click on the Social modal (ADR-060, ADR-066).</summary>
    public bool HandleSocialClick(
        ISocialSession social,
        Vector2 mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        if (_state.IsSingleplayer || !_state.IsVisible || _state.CurrentModalKind != HudModalKind.Social)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _social.HandleClick(social, _state.Chat, mouse, width, height, chatSession, localBalance);
    }

    /// <summary>Scrolls the active list inside the Social modal (ADR-060, ADR-066).</summary>
    public bool HandleSocialScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (_state.IsSingleplayer || !_state.IsVisible || _state.CurrentModalKind != HudModalKind.Social)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _social.HandleScroll(slotDelta, mouse, width, height, _state.Chat);
    }

    /// <summary>Appends a typed character to whichever Social modal text field is focused.</summary>
    public bool AppendSocialChar(char ch) => _state.Social.AppendChar(ch);

    /// <summary>Deletes one character from whichever Social modal text field is focused.</summary>
    public bool BackspaceSocialInput() => _state.Social.Backspace();

    /// <summary>Cycles Tab between Create Guild name and tag fields.</summary>
    public bool CycleSocialInputs() => _state.Social.CycleCreateInputs();

    /// <summary>Submits the active Social input form or confirms the open dialog on Enter.</summary>
    public bool HandleSocialEnter(ISocialSession social, long localBalance)
    {
        ArgumentNullException.ThrowIfNull(social);
        return _state.Social.IsOpen && _social.HandleEnterPressed(social, localBalance);
    }

    /// <summary>Handles Escape inside the Social modal (closes confirm dialog or blurs focused field first).</summary>
    public bool HandleSocialEscape() => _state.Social.IsOpen && _social.HandleEscapePressed();

    /// <summary>Scrolls the chat log when the wheel turns over it; returns whether it did (ADR-058).</summary>
    public bool HandleChatScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_state.IsVisible || _state.HasActiveModal || this.IsBuildPaletteVisible)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleScroll(slotDelta, mouse, width, height);
    }

    /// <summary>Handles clicking the active HUD navigation banner: <c>[X]</c> stops navigation; the banner body centers the World Map on the target.</summary>
    public bool TryHandleMinimapNavigationBannerClick(IWorldReadModel world, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth) = this.ToCanvas(mousePos, viewportWidth);
        if (!_state.IsVisible || _state.HasActiveModal || !_exploration.Archive.TryGetActiveTarget(out MapNavigationTarget target))
        {
            return false;
        }

        if (MinimapRadarWidget.GetNavigationCloseRect(viewportWidth, _settings.ShowMinimap).Contains(mousePos))
        {
            _exploration.Archive.ClearActiveNavigation();
            return true;
        }

        if (MinimapRadarWidget.GetNavigationBannerRect(viewportWidth, _settings.ShowMinimap).Contains(mousePos))
        {
            this.OpenWorldMapModal(world);
            _state.WorldMap.CenterOnTile(target.TileX, target.TileY);
            return true;
        }

        return false;
    }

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

    /// <summary>Opens the Codex modal locally (ADR-079).</summary>
    public void OpenCodexModal()
    {
        _state.CloseAllModals();
        _state.Codex.ResetScrolls();
        _state.ShowCodexModal = true;
    }

    /// <summary>Opens the pet window (ADR-104).</summary>
    public void OpenPetModal(IWorldReadModel world)
    {
        _state.CloseAllModals();
        _modalDispatch.PetWindow.OnOpened(world);
        _state.ShowPetModal = true;
    }

    /// <summary>Processes mouse clicks inside the pet window.</summary>
    public bool HandlePetClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, bool leftClickPressed, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_state.IsVisible || !_state.ShowPetModal || !leftClickPressed || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_modalDispatch.PetWindow.HandleClick(mousePos, world, controller, viewportWidth, viewportHeight))
        {
            _state.ShowPetModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Processes mouse clicks inside the Codex modal.</summary>
    public bool HandleCodexClick(IWorldReadModel world, Vector2 mousePos, bool leftClickPressed, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_state.IsVisible || !_state.ShowCodexModal || !leftClickPressed || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_modalDispatch.CodexModal.HandleClick(mousePos, _state.Codex, world, viewportWidth, viewportHeight))
        {
            _state.ShowCodexModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Handles mouse-wheel scrolling inside the Codex &amp; Cosmetic Wardrobe modal.</summary>
    public bool HandleCodexScroll(IWorldReadModel world, int delta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_state.IsVisible || !_state.ShowCodexModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _modalDispatch.CodexModal.HandleScroll(delta, mousePos, _state.Codex, world, viewportWidth, viewportHeight);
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
        return _state.IsVisible && _settings.ShowMinimap && !_state.HasActiveModal && _minimap.TryZoom(mousePos, steps, viewportWidth);
    }

    /// <summary>Scrolls the Crafting Workshop recipe list up or down.</summary>
    public void ScrollCrafting(int delta) => _craftModal.Scroll(delta);

    /// <summary>Scrolls the Blacksmith Forge Anvil gear list up or down.</summary>
    public void ScrollForge(int delta) => _forgeModal.Scroll(delta);

    /// <summary>Scrolls the active trader's stock list up or down.</summary>
    public void ScrollTradeStock(int delta, int totalItems)
    {
        int maxScroll = Math.Max(0, totalItems - TradeModalLayout.MaxStockRows);
        _state.TradeStockScrollOffset = Math.Clamp(_state.TradeStockScrollOffset + delta, 0, maxScroll);
    }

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
        if (!_state.IsVisible || !_state.ShowPlayerModal || _state.ActivePlayerTab != PlayerModalTab.Crafting || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        if (CraftingModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _state.ShowPlayerModal = false;
            return true;
        }

        return _craftModal.TryHandleClick(mousePos, world, viewportWidth, viewportHeight, out craftRecipeId, out craftQuantity);
    }

    /// <summary>Replaces the shared vector-art repository after a live client mod asset reload (ADR-071).</summary>
    internal void UpdateVectorArt(IVectorArtLibrary? art) => _art = art;

    /// <summary>Steps back inside the Pause/Options hierarchy on Escape; returns false when the root menu should close.</summary>
    public bool HandleSettingsEscape() => _settingsModal.HandleEscape();

    /// <summary>Routes scroll-wheel input inside the Settings modal when on a scrollable sub-page (ADR-071).</summary>
    public bool HandleSettingsScroll(int wheelDelta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsVisible || !_state.ShowSettingsModal || wheelDelta == 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _settingsModal.HandleScroll(wheelDelta, mousePos, viewportWidth, viewportHeight, _state.IsSingleplayer);
    }

    /// <summary>Hit-tests clicks inside the System Settings &amp; Controls modal.</summary>
    public SettingsModalAction HandleSettingsClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        SettingsModalAction action = _state.IsVisible && _state.ShowSettingsModal && viewportWidth > 0 && viewportHeight > 0
            ? _settingsModal.HandleClick(
                mousePos,
                _settings,
                viewportWidth,
                viewportHeight,
                new SettingsModalContext(
                    _state.IsSingleplayer,
                    _state.LocalCheatsEnabled,
                    _state.LocalCheatsUsed,
                    _state.IsCreativeMode ? Contracts.Common.GameMode.Creative : Contracts.Common.GameMode.Survival,
                    InWorld: true))
            : SettingsModalAction.None;
        _resources.UiScale.Choice = _settings.UiScaleChoice; // a new UI scale applies at once, in the world and back in the menus
        return action;
    }

    /// <summary>Switches between Active and Passive tabs inside the Class Skills modal.</summary>
    public bool TrySwitchSkillsModalTab(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _skillsModal.TrySwitchTab(mousePos, viewportWidth, viewportHeight);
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
        if (_state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && CharacterSheetModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _characterModal.CloseRespecPopup();
            _characterModal.CloseUpgradePopup();
            _state.ReturnToInventoryOnClose = false;
            _state.ShowPlayerModal = false;
            return false;
        }

        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the header <c>Back to Inventory</c> button inside the Class Skills modal.</summary>
    public bool TryHitTestSkillsBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (_state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && ClassSkillsModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _state.ReturnToInventoryOnClose = false;
            _state.ShowPlayerModal = false;
            return false;
        }

        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _skillsModal.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests <c>+</c> attribute allocation buttons inside the Character Info tab.</summary>
    public bool TryHitTestCharacterStatPlus(Vector2 mousePos, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        attribute = PrimaryAttributeId.MaxHealth;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestStatPlusButton(mousePos, viewportWidth, viewportHeight, out attribute);
    }

    /// <summary>Scrolls the Character Info attribute list up or down.</summary>
    public void ScrollCharacterAttributes(int delta) => _characterModal.Scroll(delta);

    /// <summary>Handles clicks on the Character Info attribute scrollbar track.</summary>
    public bool TryHandleCharacterScrollbarClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHandleScrollbarClick(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Opens the NRO 3-choice attribute upgrade popup for <paramref name="attribute"/>.</summary>
    public void OpenCharacterUpgradePopup(PrimaryAttributeId attribute) => _characterModal.OpenUpgradePopup(attribute);

    /// <summary>Closes the NRO 3-choice attribute upgrade popup.</summary>
    public void CloseCharacterUpgradePopup() => _characterModal.CloseUpgradePopup();

    /// <summary>Gets whether the NRO 3-choice attribute upgrade popup is currently open.</summary>
    public bool IsCharacterUpgradePopupOpen => _characterModal.UpgradePopupAttribute.HasValue;

    /// <summary>Opens the Potential attribute respec confirmation dialog inside the Character Info tab (ADR-081).</summary>
    public void OpenCharacterRespecPopup() => _characterModal.OpenRespecPopup();

    /// <summary>Closes the Potential attribute respec confirmation dialog.</summary>
    public void CloseCharacterRespecPopup() => _characterModal.CloseRespecPopup();

    /// <summary>Gets whether the Potential attribute respec confirmation dialog is currently open.</summary>
    public bool IsCharacterRespecPopupOpen => _characterModal.IsRespecPopupOpen;

    /// <summary>Hit-tests the header <c>Respec</c> button inside the Character Info tab.</summary>
    public bool TryHitTestCharacterRespecButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestRespecButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the Potential attribute respec confirmation dialog.</summary>
    public bool TryHitTestCharacterRespecPopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        confirmed = false;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestRespecPopup(mousePos, world, viewportWidth, viewportHeight, out confirmed);
    }

    /// <summary>Hit-tests the NRO 3-choice attribute upgrade popup.</summary>
    public bool TryHitTestCharacterUpgradePopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out PrimaryAttributeId attribute,
        out ushort amount)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        attribute = PrimaryAttributeId.MaxHealth;
        amount = 0;
        return _state.IsVisible && _state.ShowPlayerModal && _state.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _characterModal.TryHitTestUpgradePopup(mousePos, world, viewportWidth, viewportHeight, out attribute, out amount);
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

    /// <summary>Handles clicks inside the Skill Master timed training modal (ADR-080).</summary>
    public bool HandleSkillMasterClick(IWorldReadModel world, IGameplayController controller, Carbon.Desktop.Abstractions.World.Trading.ITraderSession trading, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(trading);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowSkillMasterModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        if (SkillMasterModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight) ||
            !SkillMasterModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight))
        {
            _state.ShowSkillMasterModal = false;
            return true;
        }

        SkillMasterModalWidget.ActionKind action = _modalDispatch.SkillMasterModal.TryHandleClick(world, mousePos, viewportWidth, viewportHeight, out ushort skillId);
        switch (action)
        {
            case SkillMasterModalWidget.ActionKind.StartTraining:
                _ = controller.TrySkillTraining(_state.SkillMasterNpcNetworkId, skillId, SkillTrainingOp.Start);
                return true;
            case SkillMasterModalWidget.ActionKind.SkipWithDiamonds:
                _ = controller.TrySkillTraining(_state.SkillMasterNpcNetworkId, skillId, SkillTrainingOp.SkipWithDiamonds);
                return true;
            case SkillMasterModalWidget.ActionKind.CancelTraining:
                _ = controller.TrySkillTraining(_state.SkillMasterNpcNetworkId, skillId, SkillTrainingOp.Cancel);
                return true;
            case SkillMasterModalWidget.ActionKind.OpenTomeShop:
                ulong npcId = _state.SkillMasterNpcNetworkId;
                _state.ShowSkillMasterModal = false;
                _ = trading.TryOpen(npcId);
                return true;
            case SkillMasterModalWidget.ActionKind.None:
            default:
                return true;
        }
    }

    /// <summary>Opens the Fortune Teller's Lucky Wheel modal and primes its spin result serial (ADR-082).</summary>
    public void OpenLuckyWheelModal(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        _state.OpenLuckyWheel(npcNetworkId);
        _modalDispatch.LuckyWheelModal.OnOpened(world);
    }

    /// <summary>Handles Escape while the Lucky Wheel modal is open (skips spin animation or dismisses reward card first).</summary>
    public bool HandleLuckyWheelEscape(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _state.ShowLuckyWheelModal && _modalDispatch.LuckyWheelModal.HandleEscape(world);
    }

    /// <summary>Drains one-shot audio cues produced by the Lucky Wheel animation this frame (ADR-082).</summary>
    public void ConsumeLuckyWheelAudio(
        out bool pegTick,
        out bool spinStarted,
        out bool spinLanded,
        out bool jackpotLanded,
        out bool spinRefused) =>
        _modalDispatch.LuckyWheelModal.ConsumeAudioFlags(
            out pegTick,
            out spinStarted,
            out spinLanded,
            out jackpotLanded,
            out spinRefused);

    /// <summary>Handles clicks inside the Fortune Teller's Lucky Wheel modal (ADR-082).</summary>
    public bool HandleLuckyWheelClick(
        IWorldReadModel world,
        IGameplayController controller,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowLuckyWheelModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        if (LuckyWheelModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _state.ShowLuckyWheelModal = false;
            return true;
        }

        if (!LuckyWheelModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight))
        {
            if (!_modalDispatch.LuckyWheelModal.IsSpinning)
            {
                _state.ShowLuckyWheelModal = false;
            }

            return true;
        }

        LuckyWheelModalWidget.ActionKind action = _modalDispatch.LuckyWheelModal.TryHandleClick(
            world,
            mousePos,
            viewportWidth,
            viewportHeight,
            out byte spinCount);
        if (action is LuckyWheelModalWidget.ActionKind.SpinSingle or LuckyWheelModalWidget.ActionKind.SpinMulti && spinCount > 0)
        {
            _ = controller.TrySpinLuckyWheel(_state.LuckyWheelNpcNetworkId, spinCount);
        }

        return true;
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

    /// <summary>Appends a typed character to the Creative Catalog search box (ADR-078).</summary>
    public bool AppendCreativeSearchChar(char ch)
    {
        if (!_state.IsCreativeSearchCapturingText)
        {
            return false;
        }

        if (_state.CreativeCatalog.SearchInput.AppendChar(ch))
        {
            _state.CreativeCatalog.ScrollRow = 0;
            return true;
        }

        return false;
    }

    /// <summary>Deletes the trailing character from the Creative Catalog search box (ADR-078).</summary>
    public bool BackspaceCreativeSearch()
    {
        if (!_state.IsCreativeSearchCapturingText)
        {
            return false;
        }

        if (_state.CreativeCatalog.SearchInput.Backspace())
        {
            _state.CreativeCatalog.ScrollRow = 0;
            return true;
        }

        return false;
    }

    /// <summary>Scrolls the Creative Catalog grid when the wheel turns over it (ADR-078).</summary>
    public bool ScrollCreativeCatalog(int deltaRows, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsVisible || !_state.ShowPlayerModal || _state.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_state.IsCreativeMode || _state.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (!Inventory.CreativeCatalogLayout.GetCatalogAreaRect(in layout).Contains(mousePos))
        {
            return false;
        }

        _state.CreativeCatalog.ScrollBy(deltaRows);
        return true;
    }

    /// <summary>Clicks or drags the vertical Creative Catalog scrollbar (ADR-078).</summary>
    public bool TryScrubCreativeScrollbar(Vector2 mousePos, int viewportWidth, int viewportHeight, bool mousePressed, bool mouseDown)
    {
        if (!_state.IsVisible || !_state.ShowPlayerModal || _state.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_state.IsCreativeMode || _state.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0 ||
            _state.CreativeCatalog.MaxScrollRow <= 0)
        {
            _state.CreativeCatalog.IsDraggingScrollbar = false;
            return false;
        }

        if (!mouseDown)
        {
            _state.CreativeCatalog.IsDraggingScrollbar = false;
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        RectangleF track = Inventory.CreativeCatalogLayout.GetScrollbarTrackRect(in layout);

        if (mousePressed && track.Contains(mousePos))
        {
            _state.CreativeCatalog.IsDraggingScrollbar = true;
        }

        if (!_state.CreativeCatalog.IsDraggingScrollbar)
        {
            return false;
        }

        float t = Math.Clamp((mousePos.Y - track.Y) / MathF.Max(1f, track.Height), 0f, 1f);
        _state.CreativeCatalog.ScrollRow = (int)MathF.Round(t * _state.CreativeCatalog.MaxScrollRow);
        return true;
    }

    /// <summary>Hit-tests the Creative Catalog search box and optional clear button (ADR-078).</summary>
    public bool TryHitTestCreativeSearchBox(Vector2 mousePos, int viewportWidth, int viewportHeight, out bool clearClicked)
    {
        clearClicked = false;
        if (!_state.IsCreativeMode || _state.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        return _bagModal.CreativePanel.TryHitTestSearchBox(mousePos, in layout, out clearClicked);
    }

    /// <summary>Hit-tests the Creative Destroy-Item Trash slot across all Creative tabs (ADR-078).</summary>
    public bool TryHitTestCreativeTrashButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsCreativeMode || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        return _bagModal.CreativePanel.TryHitTestTrashButton(mousePos, in layout);
    }

    /// <summary>Hit-tests the 8 protruding Creative Inventory tabs (ADR-078).</summary>
    public bool TryHitTestCreativeCategoryTab(Vector2 mousePos, int viewportWidth, int viewportHeight, out int tabIndex)
    {
        tabIndex = 0;
        if (!_state.IsCreativeMode || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (_bagModal.CreativePanel.TryHitTestCategoryTab(mousePos, in layout, out Inventory.CreativeCatalogCategory cat))
        {
            tabIndex = (int)cat;
            return true;
        }

        return false;
    }

    /// <summary>Hit-tests a catalog item in the Creative Catalog grid (ADR-078).</summary>
    public bool TryHitTestCreativeCatalogItem(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out ushort itemId,
        out int maxStack)
    {
        ArgumentNullException.ThrowIfNull(world);
        itemId = 0;
        maxStack = 1;
        if (!_state.IsVisible || !_state.ShowPlayerModal || _state.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_state.IsCreativeMode || _state.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (_bagModal.CreativePanel.TryHitTestCatalogItem(mousePos, in layout, world.Items.Rules.ItemCatalog, out Items.Definitions.ItemCatalogEntry? entry) &&
            entry is not null)
        {
            itemId = (ushort)entry.Id;
            maxStack = Math.Max(1, entry.MaxStack);
            return true;
        }

        return false;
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

    /// <summary>
    /// Routes a click to the forge window's socket tab (ADR-093). Returns whether it was consumed; <paramref name="request"/>
    /// is the action to send when the player pressed the action button on a valid action.
    /// </summary>
    public bool TryHandleForgeSocketClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out SocketRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _state.IsVisible && _state.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _forgeModal.TryHandleSocketClick(mousePos, world, viewportWidth, viewportHeight, out request);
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
        _statusStrip.ShowMinimap = _settings.ShowMinimap;
        return _statusStrip.HandleClick(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Gets whether <paramref name="mouseScreenPos"/> is over a status icon or the open details panel.</summary>
    public bool IsOverStatusStrip(IWorldReadModel world, Vector2 mouseScreenPos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mouseScreenPos, viewportWidth) = this.ToCanvas(mouseScreenPos, viewportWidth);
        _statusStrip.ShowMinimap = _settings.ShowMinimap;
        return _statusStrip.IsOver(mouseScreenPos, world.LocalStatusEffects, viewportWidth);
    }

    /// <summary>Closes the status effect details panel; returns whether it was open (Esc).</summary>
    public bool CloseStatusEffectDetails() => _statusStrip.Close();

    /// <summary>Maps a window-pixel point and window size onto the UI-scale canvas.</summary>
    private (Vector2 Point, int Width, int Height) ToCanvas(Vector2 windowPoint, int windowWidth, int windowHeight) =>
        _resources.ToCanvas(windowPoint, windowWidth, windowHeight);

    /// <summary>Maps a window-pixel point and window width onto the canvas, with the window height last seen (width-only callers).</summary>
    private (Vector2 Point, int Width) ToCanvas(Vector2 windowPoint, int windowWidth) =>
        _resources.ToCanvas(windowPoint, windowWidth);

    /// <summary>Keeps the skill bar under the minimap/clock column and the status strip (<see cref="HudLayout"/>); always returns <see langword="true"/>.</summary>
    private bool PrepareSkillBar(int viewportWidth)
    {
        _skillBar.MinTop = HudLayout.GetSkillBarMinTop(viewportWidth, _settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset);
        return true;
    }
}
