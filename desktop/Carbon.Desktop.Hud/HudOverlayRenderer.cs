// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Clock;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.Hud.Water;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Pets;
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
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Tower;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Screen-space MMORPG HUD facade composing single-responsibility RPG widgets
/// framed by <see cref="NineSliceUiSkin"/> + <see cref="UiPalette"/> in strict 3-pass Z order (SRP / ISP / DIP).
/// </summary>
public sealed class HudOverlayRenderer : IDisposable, IInventoryInputHud
{
    private readonly OxygenBarWidget _oxygenBar = new();
    private readonly TowerRunWidget _towerRun = new();
    private readonly RiftRunWidget _riftRun = new();
    private readonly HudResourceSet _resources;
    private readonly WorldExplorationTracker _exploration = new();
    private readonly HudModalDispatcher _modalDispatch;
    private IVectorArtLibrary? _art;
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
    private readonly ConnectionBannerWidget _connectionBanner = new();
    private readonly ModAssetSyncBannerWidget _modSyncBanner = new();
    private readonly ModPackIconCache _modIconCache = new();
    private readonly LevelUpBannerWidget _levelUp = new();
    private readonly AchievementBannerWidget _achievementBanner = new();
    private readonly WorldEventBannerWidget _worldEventBanner = new();
    private readonly DefenceBannerWidget _defenceBanner = new();
    private byte _lastSeenRealmTier;
    private readonly StatusEffectStripWidget _statusStrip = new();
    private readonly InteractionPromptWidget _interactionPrompt = new();
    private readonly DamageVignetteWidget _vignette = new();
    private readonly ChatPanelWidget _chat;
    private readonly SocialModalWidget _social;
    private readonly BountyTrackerWidget _bountyTracker = new();
    private readonly QuestTrackerWidget _questTracker = new();
    private readonly TreasureTrackerWidget _treasureTracker = new();
    private readonly Bosses.WorldBossWidget _worldBoss = new();
    private readonly MailIconWidget _mailIcon = new();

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
        IVectorArtLibrary? artRepository = null,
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
        _social = new SocialModalWidget(_state.Social);
        _bagModal = new InventoryModalWidget(_state);
        _art = artRepository ?? VectorArtLibrary.LoadOrDefault();
        _minimap = new MinimapRadarWidget(device);
        _worldMap = new WorldMapModalWidget(device);
        _modalDispatch = new HudModalDispatcher(
            _settingsModal,
            _bagModal,
            _characterModal,
            _craftModal,
            _skillsModal,
            _forgeModal,
            _repairWidget,
            _worldMap,
            _social);
        this.Input = new HudInput(
            _state,
            this.Settings,
            _resources,
            _art,
            _exploration,
            _modalDispatch,
            _minimap,
            _worldMap,
            _hotbar,
            _skillBar,
            _bagModal,
            _characterModal,
            _craftModal,
            _skillsModal,
            _forgeModal,
            _settingsModal,
            _buildPalette,
            _statusStrip,
            _chat,
            _social);
    }

    /// <summary>Gets the HUD's hit-tests, clicks, scrolls and text input (window pixels in, mapped onto the canvas).</summary>
    public HudInput Input { get; }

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

    /// <summary>
    /// Gets the UI scale the HUD shares with the menus (docs/art/menu-ui.md rule 21). Every method here takes the mouse and
    /// the viewport in window pixels and maps them onto the scale's canvas itself.
    /// </summary>
    public UiScaleState UiScale => _resources.UiScale;

    /// <summary>Gets the window state this HUD draws (owned and driven by the scene, audit OOP-3).</summary>
    public HudUiState State => _state;

    /// <summary>Gets the server/local community mod list state bound to Settings &gt; Mods (ADR-071).</summary>
    public SettingsModState ModSettings => _settingsModal.ModState;

    /// <summary>Replaces the shared vector-art repository after a live client mod asset reload (ADR-071).</summary>
    public void UpdateVectorArt(IVectorArtLibrary? art)
    {
        _art = art;
        _modIconCache.Clear();
        this.Input.UpdateVectorArt(art);
    }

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

    /// <inheritdoc/>
    bool IInventoryInputHud.IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        // The inventory's close button counts as outside its window, so inventory input closes the window from it as
        // from any click outside. Not while an item is carried: a click outside drops that item.
        !(_state.CarriedInventorySlot < 0 && _state.ActivePlayerTab == PlayerModalTab.Inventory &&
            this.Input.TryHitTestModalCloseButton(mousePos, viewportWidth, viewportHeight)) &&
        this.Input.IsPointInActiveModal(mousePos, viewportWidth, viewportHeight);

    /// <inheritdoc/>
    bool IInventoryInputHud.TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex) =>
        this.Input.TryHitTestInventorySlot(mousePos, viewportWidth, viewportHeight, out slotIndex);

    /// <inheritdoc/>
    InventoryDialogButton IInventoryInputHud.HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        this.Input.HitTestInventoryDialog(mousePos, viewportWidth, viewportHeight);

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

    /// <summary>Gets whether a chat offer still waits for an answer.</summary>
    public bool HasOpenChatOffer => _chat.HasOpenOffer;

    /// <summary>Accepts the newest unanswered chat offer (<c>CARBON_PARTY=accept</c>).</summary>
    public bool AcceptOpenChatOffer(IChatSession session) => _chat.AcceptOpenOffer(session);

    /// <summary>Drains pushed chat lines and advances the chat panel's idle fade (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    /// <param name="world">Optional live world read model for player and catalog command completions.</param>
    /// <param name="social">Optional social session for online friend/guild player command completions.</param>
    public void UpdateChat(
        IChatSession session,
        float frameDt,
        Vector2? mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IWorldReadModel? world = null,
        ISocialSession? social = null)
    {
        (Vector2 mouse, int width, int height) = this.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverHud = mouseWindowPos is not null && _state.IsVisible && !_state.HasActiveModal && !this.IsBuildPaletteVisible;
        _chat.Update(session, frameDt, mouseOverHud ? mouse : null, width, height, world, social);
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
    /// <param name="chatSession">Optional chat session for accepting/declining offers or unblocking players.</param>
    /// <param name="localBalance">Local player's current gold balance for founding-cost checks.</param>
    public void UpdateSocial(
        ISocialSession social,
        string selfName,
        float frameDt,
        Vector2? mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        (Vector2 mouse, _, _) = this.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverModal = mouseWindowPos is not null && _state.IsVisible && _state.CurrentModalKind == HudModalKind.Social;
        _social.Update(social, selfName, frameDt, mouseOverModal ? mouse : null, chatSession, localBalance);

        SocialSnapshot snapshot = social.Snapshot;
        _state.Chat.InGuild = snapshot.InGuild;
        _state.Chat.CanInviteToGuild = snapshot.MyRank >= GuildRank.Officer;
        _state.PlayerTargetActions = _playerTargetCount > 0
            ? PlayerTargetActions(snapshot, _playerTargets[0].Name ?? string.Empty, social.GetGuildTag(_playerTargets[0].Name ?? string.Empty)) |
              PartyActionBit(_state.Party, _playerTargets[0].Name ?? string.Empty)
            : PlayerTargetWidget.TradeOnly;
    }

    /// <summary>
    /// Gets the player target frame icons the local player can use on <paramref name="targetName"/> (ADR-060): Trade, Duel and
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
        int mask = 0b1_0011;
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

    /// <summary>The target frame's party invite bit: set when the local player may invite the target.</summary>
    internal static int PartyActionBit(PartyView? party, string targetName)
    {
        if (targetName.Length == 0 || (party is not null && (!party.IsLeader || party.Members.Count >= Carbon.Contracts.Social.SocialLimits.MaxPartyMembers)))
        {
            return 0;
        }

        for (int i = 0; party is not null && i < party.Members.Count; i++)
        {
            if (string.Equals(party.Members[i].Name, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }
        }

        return 1 << PlayerTargetWidget.PartyIcon;
    }

    /// <summary>Sends or runs the typed chat line (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance (for the World fee).</param>
    /// <param name="social">Friends and guilds, for <c>/friend</c>, <c>/gcreate</c> and the other social commands (ADR-060).</param>
    /// <param name="duel">Challenges the named player, for <c>/duel</c> (ADR-084).</param>
    /// <param name="war">Challenges the guild with the tag, for <c>/war</c> (ADR-097).</param>
    /// <param name="party">Sends a party request, for <c>/invite</c> and the other party commands (ADR-101).</param>
    public void SubmitChat(IChatSession session, long diamonds, ISocialSession? social = null, Action<string>? duel = null, Action<string>? war = null, Action<PartyAction, string>? party = null) =>
        _chat.Submit(session, diamonds, social, duel, war, party);

    /// <summary>Processes Up/Down history &amp; autocomplete selection plus Tab completion while typing (ADR-065).</summary>
    public void HandleChatTypingKeys(IChatSession session, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld) =>
        _chat.HandleTypingKeys(session, upPressed, downPressed, tabPressed, shiftHeld);

    /// <summary>Updates chunk exploration history, last-death capture, arrival checks, and async disk save.</summary>
    public void UpdateExploration(IWorldReadModel world, float frameDt, int maxChunksToBake = 4) =>
        _exploration.UpdateExploration(world, _art, _toasts, frameDt, maxChunksToBake);

    /// <summary>Queues a brief fading notification toast on the right edge of the HUD.</summary>
    /// <param name="message">The localized line.</param>
    /// <param name="tone">How the toast reads (its colours and how long it stays).</param>
    public void PushNotification(string message, NoticeTone tone = NoticeTone.Info) => _toasts.Push(message, tone);

    /// <summary>Holds the realm breakthrough banner on screen for the current realm (screenshot previews).</summary>
    public void PreviewLevelUp(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Carbon.Progression.Config.PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        _levelUp.Show(realm?.Tier ?? 1, realm?.Code ?? "forsaken_stray", hold: true);
    }

    /// <summary>Holds the achievement banner on screen (screenshot previews).</summary>
    public void PreviewAchievement(string achievementId) => _achievementBanner.Show(achievementId, hold: true);

    /// <summary>Gets the server link state the banner shows (the preview's, else the session's as of the last <see cref="Update"/>).</summary>
    public SessionLinkState LinkState => _connectionBanner.State;

    /// <summary>Gets the forge hammer animation (outcome VFX and SFX cues, ADR-020).</summary>
    public ForgeEnhancementVfx ForgeVfx => _forgeModal.Vfx;

    /// <summary>Returns the protection scroll picked in the forge window for the selected item (<c>0</c> for none).</summary>
    public ushort ResolveForgeProtection(IWorldReadModel world) => _forgeModal.ResolveProtection(world);

    private bool IsBuildPaletteVisible => _state.IsBuildPaletteShown;

    /// <summary>Gets the window-pixel centre of inventory slot <paramref name="slotIndex"/> (screenshot previews).</summary>
    public Vector2 GetInventorySlotCenter(int slotIndex, int viewportWidth, int viewportHeight)
    {
        (_, viewportWidth, viewportHeight) = this.ToCanvas(Vector2.Zero, viewportWidth, viewportHeight);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        RectangleF rect = InventoryModalWidget.GetSlotRectForTesting(in layout, slotIndex);
        return _resources.UiScale.ToWindow(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)));
    }

    /// <summary>Starts the Enchant tab's weaving effect after a request was sent.</summary>
    public void BeginEnchantPending() => _forgeModal.Enchanting.BeginPending();

    /// <summary>Gets or sets a value indicating whether the forge window shows its Enchant tab (ADR-052).</summary>
    public bool ForgeEnchantMode
    {
        get => _forgeModal.EnchantMode;
        set => _forgeModal.EnchantMode = value;
    }

    /// <summary>Gets or sets a value indicating whether the forge window shows its socket tab (ADR-093).</summary>
    public bool ForgeSocketMode
    {
        get => _forgeModal.SocketMode;
        set => _forgeModal.SocketMode = value;
    }

    /// <summary>Picks a socket and a gem on the socket tab (screenshot previews).</summary>
    public void PickSocket(int socket, byte gemCode) => _forgeModal.Sockets.Pick(socket, new Carbon.Items.Sockets.Gem(gemCode));

    /// <summary>Picks a scroll choice on the Enchant tab (screenshot previews).</summary>
    public void PickEnchantScroll(int choice) => _forgeModal.Enchanting.Pick(choice);

    /// <summary>Resolves the selected upgradable gear slot inside the Forge Anvil modal.</summary>
    public int ResolveForgeTargetSlot(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _forgeModal.ResolveTargetSlot(world);
    }

    /// <summary>Gets the screen centre of status icon <paramref name="index"/> (screenshot previews).</summary>
    public Vector2 GetStatusIconCenter(int index, int viewportWidth)
    {
        (_, viewportWidth) = this.ToCanvas(Vector2.Zero, viewportWidth);
        RectangleF icon = StatusEffectStripLayout.Icon(index, viewportWidth, this.Settings.ShowMinimap, _minimap.ColumnInset);
        return _resources.UiScale.ToWindow(new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)));
    }

    /// <summary>Opens the details of <paramref name="effectId"/> (screenshot previews).</summary>
    public void OpenStatusEffectDetails(ushort effectId) => _statusStrip.Open(effectId);

    private readonly GuildWarWidget _guildWarPanel = new();
    private readonly PetFrameWidget _petFrame = new();

    // Under the player target card and its rows, which take the top left corner while something is targeted.
    private float PetFrameTop => _state.IsSingleplayer || _playerTargetCount == 0
        ? HudLayout.TopMargin
        : (_playerTargetCount == 1 ? PlayerTargetWidget.CardRect() : PlayerTargetWidget.RowRect(_playerTargetCount - 2)).Bottom + 8f;
    private readonly PartyFrameWidget _partyFrame = new();

    // The duel notice sits under the trade request when both show.
    private float DuelNoticeTop => _state.TradeInvite is not null ? PlayerTradeInviteWidget.ColumnInset : 0f;

    // ADR-059: while a trade request shows, its notice takes the slot above the minimap and the column moves down.
    private void ApplyColumnInset()
    {
        float inset = this.DuelNoticeTop + (_state.Duel is not null ? DuelWidget.ColumnInset : 0f);
        _minimap.ColumnInset = inset;
        _minimap.Party = _state.Party;
        _worldMap.Party = _state.Party;
        _clock.ColumnInset = inset;
        _statusStrip.ColumnInset = inset;
    }

    /// <summary>
    /// Advances the HUD's per-frame model once, before <see cref="Render"/>: the animation clock, forge, toasts, exploration,
    /// target frames, the trade clock, the column inset, the modal transition and the status strip / skill bar layout.
    /// Does nothing while the HUD is hidden, the world is not ready or the window is empty (as <see cref="Render"/>).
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
        if (!_state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        _resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = _resources.UiScale.CanvasWidth;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? _resources.UiScale.ToCanvas(mouseWindow) : null;

        _animTime += frameDt;
        _state.IsCreativeMode = world.IsLocalPlayerCreative;
        _state.CreativeCatalog.SearchInput.Step(frameDt);
        _forgeModal.Update(frameDt, world);
        _petFrame.Step(world, _toasts);
        _toasts.Step(frameDt);
        _worldEventBanner.Update(world.AuthoritativeNightEvent, world.AuthoritativeNightEventPhase, frameDt);
        _connectionBanner.Update(_state.LinkPreview ?? world.LinkState, frameDt);
        _modSyncBanner.Update(_state.ModSyncPreview ?? world.ModAssetSyncProgress, _connectionBanner.IsVisible, frameDt);
        this.StepLevelUpBanner(world, frameDt);
        _achievementBanner.Step(frameDt, world as IAchievementSession);
        _exploration.TrackWorldTransition(world);

        _resources.EnsureReady();
        _resources.ReloadFontIfLanguageChanged();
        _targetWidget.UpdateTarget(world, feedback, aimedWorldPos);
        _playerTargetCount = PlayerTargetWidget.Resolve(world, _state.PlayerTargets, _playerTargets);
        _state.FrameTime = DateTimeOffset.UtcNow;
        this.ApplyColumnInset();

        _state.StepModalTransition(frameDt);
        Vector2? bgMouse = _state.HasActiveModal ? null : mouseScreenPos;
        // The death screen goes on top (ADR-031): while dead the strip draws nothing and takes no clicks.
        _statusStrip.IsSuppressed = (_state.DeathPreview ?? world.LocalDeath) is not null;
        _statusStrip.ShowMinimap = this.Settings.ShowMinimap;
        _statusStrip.Prepare(world, _resources.ActiveHudFontSet.Ui, bgMouse, viewportWidth);
        _ = this.PrepareSkillBar(viewportWidth); // After the strip: the skill bar starts under its last row.
    }

    /// <summary>
    /// Renders all screen-space RPG HUD widgets and active modals in strict 3-pass Z order. Call <see cref="Update"/> first
    /// in the same frame; this only draws (and steps the airship cutscene after drawing its frame).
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

        Matrix4x4 screenProj = ScreenProjection.TopLeft(windowWidth / _resources.UiScale.Scale, windowHeight / _resources.UiScale.Scale);
        _resources.UiSkin.PixelScale = _resources.UiScale.Scale;
        GameFontSet hudFonts = _resources.ActiveHudFontSet;
        BitmapFont hudFont = hudFonts.Ui;
        Vector2? bgMouse = _state.HasActiveModal ? null : mouseScreenPos;

        _resources.GeometryBatch.Begin(screenProj);
        _vignette.DrawGeometry(_resources.GeometryBatch, world, viewportWidth, viewportHeight, _animTime);
        _resources.GeometryBatch.End();

        HudFrame frame = new(world, hudFonts, viewportWidth, viewportHeight, bgMouse, feedback, PlayerCanvasPos: playerCanvasPos);
        if (!_state.HasActiveModal && !_state.ModalTransition.IsVisible)
        {
            // Hide the main HUD overlay whenever a modal is open (or still animating out) so the workspace fills the screen without clutter.
            this.DrawElements(HudComposition.MainHud, spriteBatch, screenProj, in frame);
            if (_chat.HasOverlay && !this.IsBuildPaletteVisible)
            {
                _chat.DrawMenuOverlay(spriteBatch, _resources.GeometryBatch, _resources.UiSkin, hudFont, in screenProj, viewportWidth, viewportHeight, hudFonts.Caption);
            }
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
            _animTime,
            _modIconCache,
            _resources.Device);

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

        if (this.Input.FocusedRect is { } focused)
        {
            this.DrawFocusRing(in focused, in screenProj);
        }

        if (_state.HasActiveModal || _state.ModalTransition.IsVisible || (_state.DeathPreview ?? world.LocalDeath) is not null)
        {
            this.DrawElements(HudComposition.CoveredNotices, spriteBatch, screenProj, in frame);
        }

        if (_connectionBanner.IsVisible)
        {
            this.DrawElements(HudComposition.ConnectionBanner, spriteBatch, screenProj, in frame);
        }

        if (_modSyncBanner.IsVisible)
        {
            this.DrawElements(HudComposition.ModAssetSyncBanner, spriteBatch, screenProj, in frame);
        }

        if (_exploration.AirshipFlightRemaining > 0f)
        {
            AirshipFlightCutscene.Render(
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
                if (!_state.IsSingleplayer)
                {
                    PlayerTargetWidget.DrawSkin(spriteBatch, _resources.UiSkin, _playerTargets.AsSpan(0, _playerTargetCount), f.BackgroundMouse, _state.PlayerTargetActions);
                }

                break;
            case HudElement.PetFrame:
                PetFrameWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.World.Pets, this.PetFrameTop);
                break;
            case HudElement.Party:
                if (!_state.IsSingleplayer && _state.Party is { } partySkin)
                {
                    PartyFrameWidget.DrawSkin(spriteBatch, _resources.UiSkin, partySkin, f.BackgroundMouse);
                }

                break;
            case HudElement.GuildWar:
                if (!_state.IsSingleplayer && _state.GuildWar is { } warSkin)
                {
                    GuildWarWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, warSkin, f.BackgroundMouse);
                }

                break;
            case HudElement.DuelNotice:
                if (!_state.IsSingleplayer && _state.Duel is { } duelSkin)
                {
                    DuelWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, this.DuelNoticeTop, duelSkin, f.BackgroundMouse);
                }

                break;
            case HudElement.TradeInvite:
                if (!_state.IsSingleplayer && _state.TradeInvite is not null)
                {
                    PlayerTradeInviteWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, f.BackgroundMouse);
                }

                break;
            case HudElement.Mail:
                if (_state.MailUnread > 0)
                {
                    MailIconWidget.DrawSkin(spriteBatch, _resources.UiSkin, HudLayout.GetClockRect(f.ViewportWidth, this.Settings.ShowMinimap, _clock.ColumnInset));
                }

                break;
            case HudElement.Clock:
                _clock.DrawSkin(
                    spriteBatch,
                    _resources.UiSkin,
                    f.ViewportWidth,
                    this.Settings.ShowMinimap,
                    f.World.AuthoritativeTimeHour,
                    f.World.AuthoritativeIsNight,
                    f.World.AuthoritativeNightEvent,
                    f.World.AuthoritativeNightEventPhase);
                break;
            case HudElement.Minimap:
                MinimapRadarWidget.DrawNavigationBannerSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, this.Settings.ShowMinimap, _exploration.Archive);
                if (this.Settings.ShowMinimap)
                {
                    _minimap.DrawSkin(spriteBatch, _resources.UiSkin, f.World, _art, f.ViewportWidth);
                }
                break;
            case HudElement.Hotbar:
                _hotbar.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth, f.ViewportHeight, hideHotbarSlots: this.IsBuildPaletteVisible);
                break;
            case HudElement.BuildPalette:
                if (this.IsBuildPaletteVisible)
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
                    _interactionPrompt.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, in onCanvas);
                }

                break;
            case HudElement.LevelUpBanner:
                _levelUp.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth, 0, 0);
                break;
            case HudElement.AchievementBanner:
                _achievementBanner.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth);
                break;
            case HudElement.WorldEventBanner:
                _worldEventBanner.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth);
                break;
            case HudElement.DefenceBanner:
                _defenceBanner.DrawSkin(spriteBatch, _resources.UiSkin, f.World.LocalDefence, f.ViewportWidth);
                break;
            case HudElement.TowerRun:
                TowerView run = f.World.Tower;
                TowerRunWidget.DrawSkin(spriteBatch, _resources.UiSkin, in run, f.ViewportWidth, f.BackgroundMouse, this.State.PointerDown);
                break;
            case HudElement.RiftRun:
                RiftView rift = f.World.Rift;
                RiftRunWidget.DrawSkin(spriteBatch, _resources.UiSkin, in rift, f.ViewportWidth, f.BackgroundMouse, this.State.PointerDown);
                break;
            case HudElement.ConnectionBanner:
                _connectionBanner.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth);
                break;
            case HudElement.ModAssetSyncBanner:
                _modSyncBanner.DrawSkin(spriteBatch, _resources.UiSkin, f.Font, f.ViewportWidth);
                break;
            case HudElement.Chat:
                if (!this.IsBuildPaletteVisible)
                {
                    _chat.DrawSkin(spriteBatch, _resources.UiSkin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight);
                }

                break;
            case HudElement.TreasureTracker:
                if (f.World.LocalTreasure is { IsShown: true } card)
                {
                    TreasureTrackerWidget.DrawSkin(spriteBatch, _resources.UiSkin, in card, f.ViewportWidth, this.GetTreasureTrackerTop(f.ViewportWidth), f.BackgroundMouse, _state.TreasureConfirmingGiveUp);
                }

                break;
            case HudElement.WorldBoss:
                if (f.World.WorldBoss.IsShown)
                {
                    Bosses.WorldBossWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.ViewportWidth, this.GetWorldBossTop(f.World, f.ViewportWidth));
                }

                break;
            case HudElement.QuestTracker:
                QuestTrackerWidget.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth, this.GetQuestTrackerTop(f.World, f.ViewportWidth));
                break;
            case HudElement.BountyTracker:
                _bountyTracker.DrawSkin(spriteBatch, _resources.UiSkin, f.World, f.ViewportWidth, this.GetBountyTrackerTop(f.World, f.ViewportWidth));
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
                if (!_state.IsSingleplayer)
                {
                    PlayerTargetWidget.DrawGeometry(_resources.GeometryBatch, _playerTargets.AsSpan(0, _playerTargetCount), _state.PlayerTargetActions);
                }

                break;
            case HudElement.PetFrame:
                PetFrameWidget.DrawGeometry(_resources.GeometryBatch, f.World, _art, this.PetFrameTop, _animTime);
                break;
            case HudElement.Party:
                if (!_state.IsSingleplayer && _state.Party is { } partyGeometry)
                {
                    PartyFrameWidget.DrawGeometry(_resources.GeometryBatch, partyGeometry);
                }

                break;
            case HudElement.GuildWar:
                if (!_state.IsSingleplayer && _state.GuildWar is { } warGeometry)
                {
                    GuildWarWidget.DrawGeometry(_resources.GeometryBatch, f.ViewportWidth, warGeometry);
                }

                break;
            case HudElement.DuelNotice:
                if (!_state.IsSingleplayer && _state.Duel is { } duelGeometry)
                {
                    DuelWidget.DrawGeometry(_resources.GeometryBatch, f.ViewportWidth, this.DuelNoticeTop, duelGeometry, _state.FrameTime);
                }

                break;
            case HudElement.TradeInvite:
                if (!_state.IsSingleplayer && _state.TradeInvite is PlayerTradeInviteView inviteGeometry)
                {
                    PlayerTradeInviteWidget.DrawGeometry(_resources.GeometryBatch, f.ViewportWidth, inviteGeometry, _state.FrameTime);
                }

                break;
            case HudElement.Mail:
                if (_state.MailUnread > 0)
                {
                    MailIconWidget.DrawGeometry(_resources.GeometryBatch, HudLayout.GetClockRect(f.ViewportWidth, this.Settings.ShowMinimap, _clock.ColumnInset));
                }

                break;
            case HudElement.Clock:
                _clock.DrawGeometry(
                    _resources.GeometryBatch,
                    f.ViewportWidth,
                    this.Settings.ShowMinimap,
                    f.World.AuthoritativeTimeHour,
                    f.World.AuthoritativeMoonPhase,
                    f.World.AuthoritativeNightEvent,
                    f.World.AuthoritativeNightEventPhase);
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
                if (this.IsBuildPaletteVisible)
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
                if (!this.IsBuildPaletteVisible)
                {
                    _chat.DrawGeometry(_resources.GeometryBatch, _art, f.ViewportWidth, f.ViewportHeight);
                }

                break;
            case HudElement.Toasts:
            case HudElement.ConnectionBanner:
            case HudElement.TowerRun:
            case HudElement.RiftRun:
                break;
            case HudElement.ModAssetSyncBanner:
                _modSyncBanner.DrawGeometry(_resources.GeometryBatch, f.Font, f.ViewportWidth);
                break;
            case HudElement.QuestTracker:
                QuestTrackerWidget.DrawGeometry(_resources.GeometryBatch, f.World, f.ViewportWidth, this.GetQuestTrackerTop(f.World, f.ViewportWidth));
                break;
            case HudElement.LevelUpBanner:
            case HudElement.BountyTracker:
                _bountyTracker.DrawGeometry(_resources.GeometryBatch, f.World, f.ViewportWidth, this.GetBountyTrackerTop(f.World, f.ViewportWidth));
                break;
            case HudElement.WorldEventBanner:
            case HudElement.DefenceBanner:
            case HudElement.AchievementBanner:
            case HudElement.DeathScreen:
            case HudElement.InteractPrompt:
            case HudElement.TreasureTracker:
            case HudElement.WorldBoss:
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
                if (!_state.IsSingleplayer)
                {
                    PlayerTargetWidget.DrawText(spriteBatch, _resources.UiSkin, f.Fonts.Ui, _playerTargets.AsSpan(0, _playerTargetCount), f.BackgroundMouse, _state.PlayerTargetActions, f.World.Progression?.Current, this.Settings.ShowRealmTitles, f.World.GetPlayerTitle(_playerTargets[0].Name ?? string.Empty));
                }

                break;
            case HudElement.Party:
                if (!_state.IsSingleplayer && _state.Party is { } partyText)
                {
                    _partyFrame.DrawText(spriteBatch, f.Fonts.Ui, partyText, f.World.Progression?.Current);
                }

                break;
            case HudElement.PetFrame:
                _petFrame.DrawText(spriteBatch, f.Fonts.Ui, f.World, this.PetFrameTop);
                break;
            case HudElement.GuildWar:
                if (!_state.IsSingleplayer && _state.GuildWar is { } warText)
                {
                    _guildWarPanel.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, warText, _state.FrameTime);
                }

                break;
            case HudElement.DuelNotice:
                if (!_state.IsSingleplayer && _state.Duel is { } duelText)
                {
                    DuelWidget.DrawText(spriteBatch, _resources.UiSkin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, this.DuelNoticeTop, duelText, _state.FrameTime, f.BackgroundMouse);
                }

                break;
            case HudElement.TradeInvite:
                if (!_state.IsSingleplayer && _state.TradeInvite is PlayerTradeInviteView inviteText)
                {
                    PlayerTradeInviteWidget.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, inviteText, _state.FrameTime);
                }

                break;
            case HudElement.Mail:
                if (_state.MailUnread > 0)
                {
                    _mailIcon.DrawText(spriteBatch, f.Font, HudLayout.GetClockRect(f.ViewportWidth, this.Settings.ShowMinimap, _clock.ColumnInset), _state.MailUnread);
                }

                break;
            case HudElement.Clock:
                _clock.DrawText(
                    spriteBatch,
                    f.Fonts.Ui,
                    f.ViewportWidth,
                    this.Settings.ShowMinimap,
                    f.World.AuthoritativeTimeHour,
                    f.World.AuthoritativeIsNight,
                    f.World.AuthoritativeDayNumber,
                    f.World.AuthoritativeMoonPhase,
                    f.World.AuthoritativeNightEvent,
                    f.World.AuthoritativeNightEventPhase);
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
                if (this.IsBuildPaletteVisible)
                {
                    _buildPalette.DrawText(spriteBatch, f.Fonts.Ui, f.World, f.World, _state.BuildPalette, f.ViewportWidth, f.ViewportHeight);
                }

                break;
            case HudElement.SkillBar:
                _skillBar.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, hoveredSkill, hideBar: this.IsBuildPaletteVisible);
                break;
            case HudElement.Toasts:
                _toasts.DrawText(spriteBatch, f.Font, f.Fonts.Numeric, f.ViewportWidth, HudLayout.GetToastTop(f.ViewportWidth, this.Settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset));
                break;
            case HudElement.InteractPrompt:
                if (!_state.HasActiveModal && _state.InteractPrompt is InteractionPrompt prompt)
                {
                    InteractionPrompt onCanvas = prompt with { ScreenAnchor = _resources.UiScale.ToCanvas(prompt.ScreenAnchor) };
                    _interactionPrompt.DrawText(spriteBatch, f.Fonts.Ui, in onCanvas);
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
            case HudElement.TowerRun:
                TowerView tower = f.World.Tower;
                _towerRun.DrawText(spriteBatch, f.Fonts.Ui, in tower, f.ViewportWidth);
                break;
            case HudElement.RiftRun:
                RiftView riftRun = f.World.Rift;
                _riftRun.DrawText(spriteBatch, f.Fonts.Ui, in riftRun, f.ViewportWidth);
                break;
            case HudElement.LevelUpBanner:
                _levelUp.DrawText(spriteBatch, f.Font, f.ViewportWidth, 0, 0);
                break;
            case HudElement.AchievementBanner:
                _achievementBanner.DrawText(spriteBatch, f.Font, f.ViewportWidth);
                break;
            case HudElement.WorldEventBanner:
                _worldEventBanner.DrawText(spriteBatch, f.Font, f.ViewportWidth);
                break;
            case HudElement.DefenceBanner:
                _defenceBanner.DrawText(spriteBatch, f.Font, f.World.LocalDefence, f.ViewportWidth);
                break;
            case HudElement.ConnectionBanner:
                _connectionBanner.DrawText(spriteBatch, f.Font, f.ViewportWidth);
                break;
            case HudElement.ModAssetSyncBanner:
                _modSyncBanner.DrawText(spriteBatch, f.Font, f.ViewportWidth);
                break;
            case HudElement.Chat:
                if (!this.IsBuildPaletteVisible)
                {
                    _chat.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.NumericCaption, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
                }

                break;
            case HudElement.TreasureTracker:
                if (f.World.LocalTreasure is { IsShown: true } hunt)
                {
                    _treasureTracker.DrawText(spriteBatch, f.Font, in hunt, f.ViewportWidth, this.GetTreasureTrackerTop(f.ViewportWidth), _state.TreasureConfirmingGiveUp);
                }

                break;
            case HudElement.WorldBoss:
                if (f.World.WorldBoss is { IsShown: true } boss)
                {
                    _worldBoss.DrawText(spriteBatch, f.Font, in boss, DateTimeOffset.UtcNow, f.World.ChunkWorld.TileSize, f.ViewportWidth, this.GetWorldBossTop(f.World, f.ViewportWidth));
                }

                break;
            case HudElement.QuestTracker:
                _questTracker.DrawText(spriteBatch, f.Font, f.World, f.ViewportWidth, this.GetQuestTrackerTop(f.World, f.ViewportWidth));
                break;
            case HudElement.BountyTracker:
                _bountyTracker.DrawText(spriteBatch, f.Font, f.World, f.ViewportWidth, this.GetBountyTrackerTop(f.World, f.ViewportWidth));
                break;
            case HudElement.DeathVeil:
            case HudElement.DeathScreen:
            case HudElement.UnderwaterVeil:
            default:
                break;
        }
    }

    /// <summary>Gets where the treasure tracker starts: at the foot of the right-hand column.</summary>
    public float GetTreasureTrackerTop(int viewportWidth) =>
        HudLayout.GetStackBottom(viewportWidth, this.Settings.ShowMinimap, _statusStrip.Rows, _minimap.ColumnInset) + HudLayout.Gap;

    // The boss card sits under a hunt's card.
    private float GetWorldBossTop(IWorldReadModel world, int viewportWidth) =>
        this.GetTreasureTrackerTop(viewportWidth) + (world.LocalTreasure.IsShown ? TreasureTrackerWidget.Height + HudLayout.Gap : 0f);

    // The quest card moves down while a hunt's or the boss's card shows above it.
    private float GetQuestTrackerTop(IWorldReadModel world, int viewportWidth) =>
        this.GetWorldBossTop(world, viewportWidth) + (world.WorldBoss.IsShown ? Bosses.WorldBossWidget.Height + HudLayout.Gap : 0f);

    // The bounty rows start under the quest card.
    private float GetBountyTrackerTop(IWorldReadModel world, int viewportWidth) =>
        this.GetQuestTrackerTop(world, viewportWidth) + (QuestTrackerWidget.IsShown(world) ? QuestTrackerWidget.Height + HudLayout.Gap : 0f);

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

    private void StepLevelUpBanner(IWorldReadModel world, float frameDt)
    {
        if (world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower) is { } realm)
        {
            if (_lastSeenRealmTier != 0 && realm.Tier > _lastSeenRealmTier)
            {
                _levelUp.Show(realm.Tier, realm.Code);
            }

            _lastSeenRealmTier = realm.Tier;
        }

        _levelUp.Step(frameDt);
    }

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
            _modIconCache.Dispose();
            _worldMap.Dispose();
            _minimap.Dispose();
            _resources.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
