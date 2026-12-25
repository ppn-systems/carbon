// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay;
using Carbon.Desktop.Abstractions.Hud;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
#if DEBUG
using Silk.NET.OpenGL;
#endif
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Gameplay.Bounties;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Gameplay.Smelting;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Hud.Settings;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Primary playable 2.5D MMORPG world scene orchestrating input polling, <see cref="IWorldSession"/> updates,
/// <see cref="CameraRig2D"/> tracking, <see cref="WorldSceneRenderer"/> passes, <see cref="HudOverlayRenderer"/> HUD/Minimap,
/// modal routing, telemetry, and capture hooks.
/// </summary>
public sealed class WorldGameplayScene : GameScene, IKeyCaptureHost
{
    private readonly MenuFlow _flow;
    private readonly WorldSoundProbe _soundProbe = new();
    private WorldSoundDirector? _sound;
    private readonly IWorldSession _session;
    private readonly AutoAttackDriver _autoAttack = new();
    private readonly DesktopOptions _options;
    private readonly Camera2D _camera;
    private readonly WorldSceneTelemetry _telemetry = new();
    private readonly ScreenshotKeeper _screenshots;

    private readonly List<(int ChunkX, int ChunkY)> _dirtyChunksScratch = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _meshChunksScratch = new(16);
    private readonly List<HudNotice> _notificationsScratch = new(16);

    private CameraRig2D? _cameraRig;
    private readonly BossEntranceLean _bossLean = new();
    private WorldSceneRenderer? _worldRenderer;
    private HudOverlayRenderer? _hudRenderer;
    private readonly WindowKeyboard _windowKeyboard = new();
    private HudUiState _hudState = new(); // the HUD's window state; the renderer only reads it (audit OOP-3)
    private TradeInteraction? _trade;
    private FurnaceInteraction? _furnace;
    private ChestInteraction? _chest;
    private GuildVaultInteraction? _guildVault;
    private AuctionInteraction? _auction;
    private MailInteraction? _mail;
    private BountyBoardInteraction? _bountyBoard;
    private PlayerTradeInteraction? _playerTrade;
    private readonly TreasureInteraction _treasure = new();
    private DuelInteraction? _duels;
    private readonly PressOwners _presses = new();
    private PointerOverHud? _pointer;
    private ArenaGroundFeed? _arenaGround;
    private GuildWarInteraction? _guildWars;
    private PartyInteraction? _party;
    private RepairInteraction? _repair;
    private IWorldSceneCapture? _worldCapture;
    private GameplayHotkeyRouter? _hotkeys;
    private WorldInteractionInput? _worldInput;
    private WorldModalInputRouter? _modalRouter;
    private OpenWindowInput? _windowInput;
    private HotbarKeys? _hotbarKeys;
    private WindowReach? _windowReach;
    private ChatInput? _chatInput;
    private TextEntry? _textEntry;
    private AccountPasswordInteraction? _accountPassword;
    private CreativeFlight? _flight;
    private ForgeStation? _forge;
    private RiftAutomation? _riftAutomation;
    private Task? _pendingLogoutTask;
    private float _pendingLogoutSeconds;
    private float _autoWalked;

    private Vector2 _mouseScreenPosition;
    private Vector2 _mouseWorldPosition;
    private int _frameCount;
    private readonly InventoryInputController _inventoryInput;
    private readonly InteractionController _interaction;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Func<ulong, float>? _textTopOf;
    private readonly Action<int, int> _evictDistantMeshes;
    private Carbon.Graphics.Windowing.Abstractions.IInputState? _boundTextInput;
    private bool _signedOutMenuOpened;
    private int _appliedModAssetsVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldGameplayScene"/> class.
    /// </summary>
    /// <param name="flow">Menu flow holding the initialized session, options and shared camera.</param>
    internal WorldGameplayScene(MenuFlow flow)
        : base("WorldGameplay")
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        IWorldSession session = flow.Session;
        DesktopOptions options = flow.Options;
        Camera2D camera = flow.Camera;
        _session = session;
        _options = options;
        _screenshots = new ScreenshotKeeper(new PictureFolder(options.PicturesFolder));
        _inventoryInput = new InventoryInputController(_session);
        _interaction = new InteractionController(_session);
        _camera = camera;
        _worldToScreen = world => _camera.WorldToScreen(in world);
        _evictDistantMeshes = (cx, cy) => _worldRenderer?.EvictDistant(cx, cy, 7);
    }

    /// <summary>Gets the HUD's window state (tests).</summary>
    internal HudUiState HudState => _hudState;

    internal HudOverlayRenderer? HudRenderer => _hudRenderer;

    // A death takes the frame back from the waiting row, so it waits for nothing then.
    bool IKeyCaptureHost.IsCapturingKey => _session.Death.View is null && _hudRenderer?.SettingsWindow.IsCapturingKey == true;

    /// <summary>Gets the HUD's UI settings (tests).</summary>
    internal UiSettings Settings => _hudRenderer!.Settings;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);

        _ = _flow.Mods.PollModAssetRefresh();
        _cameraRig = new CameraRig2D(_camera, _options.MacroView);
        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        _worldRenderer = new WorldSceneRenderer(context.Device, _options, _flow.Mods.VectorArt.Value, _flow.Mods.Roots);
        _appliedModAssetsVersion = _flow.Mods.ModAssetsVersion;
        _hudState = new HudUiState
        {
            IsSingleplayer = _flow.Target.IsSingleplayer,
            LocalCheatsEnabled = _flow.Target.IsSingleplayer && _flow.Target.ActiveLocalWorld?.AllowCheats == true,
            LocalCheatsUsed = _flow.Target.IsSingleplayer && (_flow.Target.ActiveLocalWorld?.CheatsUsed == true || _flow.Target.ActiveLocalWorld?.AllowCheats == true),
        };
        _hudRenderer = new HudOverlayRenderer(context.Device, _options.MapsDirectory, _worldRenderer.VectorArt, _hudState, _flow.Ui, _flow.Files)
        {
            PlayPlace = _flow.Target.PlayPlace,
            Window = _flow.Window,
        };
        if (_flow.Audio is not null)
        {
            _sound = new WorldSoundDirector(_flow.Audio);
            _worldRenderer.SoundSink = _sound;
            _hudRenderer.ForgeVfx.SfxCue += _sound.OnForgeCue;
            _hudRenderer.AudioDevices = _flow.Audio.OutputDevices;
        }
        _inventoryInput.AttachHud(_hudRenderer);
        _repair = new RepairInteraction(_session, _hudState, _options, _flow.Ui);
        _furnace = new FurnaceInteraction(_session, _hudRenderer, _options);
        _chest = new ChestInteraction(_session, _hudRenderer);
        _guildVault = new GuildVaultInteraction(_session, _hudRenderer);
        _auction = new AuctionInteraction(_session, _hudRenderer);
        _mail = new MailInteraction(_session, _hudRenderer, _options);
        _bountyBoard = new BountyBoardInteraction(_session, _hudRenderer);
        _playerTrade = new PlayerTradeInteraction(_session, _hudRenderer, _options);
        if (_sound is not null)
        {
            _playerTrade.SfxCue += _sound.OnPlayerTradeCue;
        }
        _duels = new DuelInteraction(_session, _hudRenderer, _options);
        _arenaGround = new ArenaGroundFeed(_session, _hudState);
        if (_sound is not null)
        {
            _duels.FightStarted += _sound.OnNotification;
        }

        _guildWars = new GuildWarInteraction(_session, _hudRenderer, _options);
        _party = new PartyInteraction(_session, _hudRenderer, _options);
        _riftAutomation = new RiftAutomation(_session, _hudRenderer, _options);
        _worldCapture = _flow.Capture?.CreateWorldCapture(_session, _hudRenderer, _options);
        _trade = new TradeInteraction(_session, _hudRenderer, _options, this.IsTraderNpc, this.OpenForgeWindow, () => _repair.Open(RepairVenue.Blacksmith));
        _forge = new ForgeStation(_session, _hudRenderer.PushNotification, _hudRenderer.ForgeVfx, _hudState, _inventoryInput, _options);
        _hotkeys = new GameplayHotkeyRouter(_session, _hudRenderer, _hudState, _inventoryInput, _repair, _forge.Toggle);
        _worldInput = new WorldInteractionInput(_session, _hudRenderer, _inventoryInput, _interaction, _trade,
            new InteractionWindows(_session, _hudRenderer, this.OpenForgeWindow, _bountyBoard.Open));
        _modalRouter = new WorldModalInputRouter(
            _session,
            _hudRenderer,
            _hudState,
            _inventoryInput,
            _options,
            _flow,
            this.ApplyZoomPreset,
            task => _pendingLogoutTask = task);
        _windowInput = new OpenWindowInput(_session, _hudRenderer.Input, _hudState, _modalRouter, _trade, _repair, _furnace, _chest, _guildVault, _auction, _mail, _bountyBoard, _playerTrade);
        _hotbarKeys = new HotbarKeys(_session, _hudRenderer.InventoryTab, _hudState, _inventoryInput);
        _windowReach = new WindowReach(_session, _hudState, _options);
        _chatInput = new ChatInput(_session, _hudRenderer.ChatPanel, _hudRenderer.SocialWindow, _hudState, _duels, _guildWars, _party);
        _accountPassword = new AccountPasswordInteraction(_hudRenderer, _hudState, _flow);
        _textEntry = new TextEntry(_session, _hudState, _hudRenderer.Input, _hudRenderer.Settings);
        _pointer = new PointerOverHud(_session, _hudRenderer);
        _flight = new CreativeFlight(_session, _hudRenderer.PushNotification, _hudState, _options);
        if (!_options.MacroView)
        {
            this.ApplyZoomPreset(_hudRenderer.Settings.Display.CameraZoomPreset);
        }

        _worldRenderer.EnsureWorldBound(_session);

        Vector2 focusPos = _session.LocalPlayerInterpolatedPosition;
        if (_options.FocusTileX.HasValue && _options.FocusTileY.HasValue)
        {
            focusPos = new Vector2((_options.FocusTileX.Value + 0.5f) * _options.TileSize, (_options.FocusTileY.Value + 0.5f) * _options.TileSize);
        }
        else if (_options.FocusBiome is BiomeKind focusBiome)
        {
            ChunkWorld2D world = _session.ChunkWorld;
            (int sx, int sy) = world.SpawnTile;
            if (world.Generator is ProceduralWorldGenerator procGen && BiomeLocator.TryFind(procGen, focusBiome, sx, sy, 4000, out int bx, out int by))
            {
                focusPos = new Vector2((bx + 0.5f) * world.TileSize, (by + 0.5f) * world.TileSize);
                Console.WriteLine($"[Focus] {focusBiome} at tile {bx},{by}");
            }
            else
            {
                Console.WriteLine($"[Focus] No {focusBiome} tile within 4000 tiles of spawn");
            }
        }

        _cameraRig.SnapTo(focusPos);
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        _boundTextInput = context.Input;
        _boundTextInput.CharacterReceived += this.OnCharacterReceived;
        _boundTextInput.EditingKeyTyped += this.OnEditingKeyTyped;
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _boundTextInput?.CharacterReceived -= this.OnCharacterReceived;
        _boundTextInput?.EditingKeyTyped -= this.OnEditingKeyTyped;
        _boundTextInput = null;
        ArgumentNullException.ThrowIfNull(context);
        _modalRouter?.SaveModChoicesOnLeave(leavingWorld: true);
        _hudRenderer?.SettingsWindow.ReleaseSlider();
        _telemetry.Release(context.Window);

        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);

        if (_pendingLogoutTask is not null)
        {
            _pendingLogoutSeconds += (float)dt;
            this.PollPendingLogout(context);
            return;
        }

        if (!_session.IsReady || _cameraRig is null || _worldRenderer is null || _hudRenderer is null)
        {
            return;
        }

        _ = _flow.Mods.PollModAssetRefresh();
        if (_appliedModAssetsVersion != _flow.Mods.ModAssetsVersion)
        {
            _appliedModAssetsVersion = _flow.Mods.ModAssetsVersion;
            _worldRenderer.ReloadModAssets(_flow.Mods.Roots, _flow.Mods.VectorArt.Value);
            _hudRenderer.UpdateVectorArt(_worldRenderer.VectorArt);
        }

        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        // Whose this frame's mouse buttons are is decided before anyone reads them.
        KeyBindings keys = _hudRenderer.Settings.Keys.Bindings;
        MouseSnapshot mouse = context.Input.Mouse;
        PressShare share = _presses.Decide(mouse, keys, _pointer!.PlaceOf(mouse.Position, context.WindowWidth, context.WindowHeight));
        if (share.DismissesMenus)
        {
            _hudRenderer.CloseMenus();
        }

        DesktopInputFrame input = DesktopInputController.Poll(context.Input, keys, share);
        _hudState.PointerDown = input.LeftMouseDown;
        if (_worldCapture is not null)
        {
            input = _worldCapture.PinInput(in input);
            _worldCapture.BeforeUpdate(_frameCount);
            _mouseScreenPosition = _worldCapture.ApplyFrameAids(context.WindowWidth, context.WindowHeight, _worldRenderer.FeedbackTracker, _frameCount) ?? input.MouseScreenPosition;
        }
        else
        {
            _mouseScreenPosition = input.MouseScreenPosition;
        }
        _mouseWorldPosition = _camera.ScreenToWorld(in _mouseScreenPosition);
        _worldInput!.Hear(in input);
        _worldRenderer.PreviewDowned = _hudState.DeathPreview is not null;
        // A Controls row waiting for a key takes the whole frame; a death takes it back.
        if (_session.Death.View is null && _hudRenderer.SettingsWindow.PollKeyCapture(context.Input, context.WindowWidth, context.WindowHeight))
        {
            _session.Update(dt, Vector2.Zero, sprint: false);
            this.PlaySounds(Vector2.Zero, sprint: false, dt);
            return;
        }

        input = _windowKeyboard.Apply(in input, _session, _hudRenderer, _hudState, context.WindowWidth, context.WindowHeight);

        // Dying closes the chat line: Enter and Escape are not left to a text field behind the death screen.
        if (_hudState.Chat.InputLine.IsTyping && _session.Death.View is not null)
        {
            _hudState.Chat.InputLine.Cancel();
        }

        if (DeathScreenInput.Handle(_session, _hudRenderer, input.ConfirmPressed && !_hudState.IsCapturingText, input.LeftClickPressed, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight))
        {
            if (_hudState.HasActiveModal)
            {
                _hudState.CloseAllModals();
                _inventoryInput.ResetDragState();
                _hudRenderer.SettingsWindow.ReleaseSlider();

                // The frame ends here, so tell the server now rather than after the respawn.
                _furnace?.Sync(_frameCount);
            }

            // An offer can be answered for this player meanwhile; its buttons go with it.
            if (!_hudState.IsSingleplayer)
            {
                _guildWars?.Sync(_frameCount);
                _party?.Sync(_frameCount);
            }

            _session.Update(dt, Vector2.Zero, sprint: false);
            _hudRenderer.FollowDeath(_session);
            this.PlaySounds(Vector2.Zero, sprint: false, dt);
            return;
        }

        _accountPassword!.Update(in input, (float)dt);
        bool wasSettingsOpen = _hudState.ShowSettingsModal;
        _hotkeys!.RouteEscape(in input);
        _modalRouter!.SaveModChoicesOnLeave();
        // A held slider follows the pointer, and is written once its window is gone, whichever way it went.
        _hudRenderer.SettingsWindow.HoldSlider(context.Input, context.WindowWidth, context.WindowHeight);
        if (!wasSettingsOpen && _hudState.ShowSettingsModal)
        {
            _hudRenderer.ModSettings.Load(
                _options.ResolveEffectiveModsDirectory(),
                _session.ServerModAssets?.ServerMods ?? [],
                _session.IsConnected);
        }

        _trade?.Sync(_frameCount);
        _furnace?.Sync(_frameCount);
        _chest?.Sync();
        if (!_hudState.IsSingleplayer)
        {
            _guildVault?.Sync();
            _auction?.Sync();
        }

        _hudState.TreasureConfirmingGiveUp = _treasure.IsConfirmingGiveUp(_hudState.FrameTime);
        _bountyBoard?.Sync();
        _mail?.Sync((float)dt);
        _mail?.Automate(_frameCount);
        if (!_hudState.IsSingleplayer)
        {
            _playerTrade?.Sync(_frameCount);
            _duels?.Sync(_frameCount);
            _guildWars?.Sync(_frameCount);
            _party?.Sync(_frameCount);
            _riftAutomation?.Step(_frameCount);
        }

        _repair?.Update((float)dt, _frameCount);
        _textEntry?.Step(context.Input.Keyboard, (float)dt);
        _inventoryInput.RepeatDialogStep(in input, context.WindowWidth, context.WindowHeight, (float)dt);

        // One target per frame: the E prompt is drawn over it and E acts on it (InteractionController).
        _ = _interaction.Refresh();
        // A hidden HUD draws no window, so none takes input from the player who cannot see it.
        if (_hudState.ShowSettingsModal && _hudState.IsVisible)
        {
            _ = _hudRenderer.SettingsWindow.HandleSettingsScroll(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            _modalRouter!.HandleSettingsModalClick(in input, context.WindowWidth, context.WindowHeight);
            _modalRouter.HandleModsPageKeys(context.Input, context.WindowWidth, context.WindowHeight);

            // Another window's key switches to it from the pause menu too; the HUD stays as it is under a menu.
            _hotkeys!.RouteToggles(input with { ToggleHudPressed = false });
            _session.Update(dt, Vector2.Zero, sprint: false);
            this.PlaySounds(Vector2.Zero, sprint: false, dt);
            return;
        }

        bool chatUsedClick = _chatInput!.Route(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        if (input.LeftClickPressed && _hudState.HasActiveModal && _hudState.IsVisible)
        {
            _flow.Audio?.Click();
        }

        _hotkeys!.RouteToggles(in input);
        _worldInput!.TrackMoveDirection(input.MoveDirection);

        _forge!.StartPreviewOnce();

        _windowReach!.Update();

        _modalRouter!.HandleScrollWheel(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);

        _hotbarKeys!.Handle(in input, context.WindowWidth, context.WindowHeight);

        if (!_hudState.ShowPlayerModal || _hudState.ActivePlayerTab != PlayerModalTab.Inventory)
        {
            _hudRenderer?.InventoryDialog.Close();
        }

        if (!_windowInput!.Handle(in input, context.WindowWidth, context.WindowHeight) &&
            !_hudState.Chat.InputLine.IsTyping && !chatUsedClick &&
            !this.HandleHudButtons(in input, context.WindowWidth, context.WindowHeight))
        {
            _worldInput!.Handle(in input, _mouseWorldPosition, context.WindowWidth, context.WindowHeight);
        }

        if (_hudState.IsVisible)
        {
            _modalRouter.HandleCarriedDrop(in input);
        }

        if (!_hudState.IsCapturingText && input.ToggleDebugPressed)
        {
            _worldRenderer.ShowDebugOverlay = !_worldRenderer.ShowDebugOverlay;
            Console.WriteLine($"[Debug] Solid collision overlay: {(_worldRenderer.ShowDebugOverlay ? "ON" : "OFF")}");
        }

        if (!_hudState.IsCapturingText && input.ScreenshotPressed)
        {
            _screenshots.Ask();
        }

        if (!_hudState.IsCapturingText && input.ZoomMultiplier.HasValue)
        {
            _cameraRig.AdjustZoom(input.ZoomMultiplier.Value);
        }

        if (_options.AutoAttackSeconds > 0f)
        {
            _autoAttack.Update((float)dt, _options.AutoAttackSeconds, _session, _session);
        }

        Vector2 move = _hudState.IsCapturingText
            ? Vector2.Zero
            : (_options.AutoWalk is (float awx, float awy) ? this.AutoWalk(awx, awy, (float)dt) : input.MoveDirection);
        if (_worldCapture is not null)
        {
            move = _worldCapture.SteerMovement(move, _session.RemoteEntities, _session.LocalPlayerInterpolatedPosition);
        }
        bool sprint = !_hudState.IsCapturingText && input.Sprint;
        bool jump = _flight!.Jump(in input, (float)dt);

        _session.Update(dt, move, sprint, jump);

        this.FlushSessionFeeds();

        Vector2 playerPos = _session.LocalPlayerInterpolatedPosition;
        float tileSize = _session.ChunkWorld.TileSize;
        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);

        _telemetry.Update(context.Window, _session, _session, _worldRenderer.VectorArt, ptx, pty, _evictDistantMeshes);
        _hudRenderer?.UpdateExploration(_session, (float)dt, _options.CaptureFrames > 0 || _options.AutoExit ? int.MaxValue : 4);

        bool inside = _worldRenderer.TryGetBuildingAt(playerPos, out RectangleF room);
        float rateDt = _options.CaptureFrames > 0 ? 1f / 15f : (float)dt;
        _cameraRig.Update(playerPos, inside, in room, rateDt);
        _bossLean.Apply(_camera!, playerPos, _session.RemoteEntities, tileSize, !inside && !_worldRenderer.Feel.ReduceMotion, rateDt);
        this.PlaySounds(move, sprint, dt);
    }

    // Every frame that shows the world sounds it, under the death screen and the pause menu too.
    private void PlaySounds(Vector2 move, bool sprint, double dt)
    {
        if (_sound is not null)
        {
            WorldSoundFrame soundFrame = _soundProbe.Read(_session, _hudState, _camera.Position, move, sprint, _worldRenderer!.NightFactor > 0.5f, _worldRenderer.RainIntensity);
            _sound.Update(in soundFrame, _session.RemoteEntities, (float)dt);
        }
    }

    /// <summary>Gets what the world renderer honours of the player's settings.</summary>
    internal static ImpactFeelOptions FeelOf(UiSettings settings) =>
        new(settings.Display.ScreenShake, settings.Display.ReduceFlashes, settings.Display.ReduceMotion);

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (_pendingLogoutTask is not null)
        {
            this.RenderPendingLogout(context, spriteBatch);
            return;
        }

        if (_cameraRig is null || _worldRenderer is null || _hudRenderer is null || !_session.IsReady)
        {
            return;
        }

        float frameDt = _options.CaptureFrames > 0 ? 1f / 15f : (float)dt;
        _worldRenderer.EnsureWorldBound(_session);
        _worldRenderer.Feel = FeelOf(_hudRenderer.Settings);
        _worldRenderer.QualityChoice = _hudRenderer.Settings.Display.GraphicsQuality; // cosmetic only (ADR-041)
        _worldRenderer.PixelArtMode = _hudRenderer.Settings.Display.PixelArtMode; // cosmetic only (ADR-051)
        _worldRenderer.PixelScaleChoice = _hudRenderer.Settings.Display.PixelScaleChoice;
        _arenaGround?.Show(_worldRenderer.DuelRing, _worldRenderer.WarFlags);
        _worldRenderer.Render(
            _session,
            _cameraRig,
            context.WindowWidth,
            context.WindowHeight,
            frameDt,
            _options.TimeScale,
            spriteBatch,
            _hudRenderer.Font,
            _mouseWorldPosition,
            _hudRenderer.Settings.Display.ShowCombatNumbers,
            _hudState.BuildPalette,
            _hudRenderer.WorldFontSet,
            _hudRenderer.Settings.Display.ShowRealmTitles);
        _hudRenderer.QualityInUse = _worldRenderer.Quality;

        // No prompt while dead: Update stops refreshing the target then (ADR-031 death screen).
        _hudState.InteractPrompt = _session.Death.View is null ? _interaction.BuildPrompt(_worldToScreen, HeroOutline.LocalBox(_session, _worldRenderer.VectorArt), _textTopOf ??= _worldRenderer.TextTopOf, _worldRenderer.HeroPlateBox) : null;
        Vector2 playerScreen = _worldToScreen(_session.LocalPlayerInterpolatedPosition - new Vector2(0f, _session.LocalPlayerJumpHeight));
        _hudRenderer.Update(_session, context.WindowWidth, context.WindowHeight, frameDt, _mouseScreenPosition, _worldRenderer.FeedbackTracker, _mouseWorldPosition);
        if (_hudRenderer.LinkState is SessionLinkState.SignedOut or SessionLinkState.PlayedElsewhere && !_signedOutMenuOpened)
        {
            // The session cannot recover (refused sign-in, or the hero was entered elsewhere): offer Back to Title Screen.
            _signedOutMenuOpened = true;
            _hudRenderer.OpenSettings(SettingsPage.Menu);
        }

        _hudRenderer.Render(
            _session,
            spriteBatch,
            context.WindowWidth,
            context.WindowHeight,
            frameDt,
            _mouseScreenPosition,
            _worldRenderer.FeedbackTracker,
            playerScreen,
            _worldRenderer.TimeOfDayHour,
            _worldRenderer.NightFactor,
            _worldRenderer.RainIntensity,
            _worldRenderer.NightDepth,
            _cameraRig.Camera.Zoom);
        LuckyWheelSounds.Play(_hudRenderer.LuckyWheelWindow, _flow.Audio);

        base.Render(context, spriteBatch, dt);
        _screenshots.AfterDraw(context.Window.Device.Gl, context.Window.Width, context.Window.Height);

        _frameCount++;
        if (_worldCapture is not null)
        {
            bool interactionsWaiting =
                _trade?.IsCaptureWaiting(_frameCount) == true || _repair?.IsCaptureWaiting(_frameCount) == true ||
                _furnace?.IsCaptureWaiting(_frameCount) == true || _playerTrade?.IsCaptureWaiting(_frameCount) == true ||
                _duels?.IsCaptureWaiting(_frameCount) == true || _guildWars?.IsCaptureWaiting(_frameCount) == true ||
                _party?.IsCaptureWaiting(_frameCount) == true || _riftAutomation?.IsCaptureWaiting(_frameCount) == true ||
                _mail?.IsCaptureWaiting(_frameCount) == true;
            _worldCapture.AfterFrame(
                context,
                _frameCount,
                interactionsWaiting,
                _session.RemoteEntities,
                _session.LocalWater,
                _worldToScreen,
                _session.Death.View is not null);
        }

#if DEBUG
        GLEnum glError = context.Device.Gl.GetError();
        if (glError != GLEnum.NoError)
        {
            Console.WriteLine($"[OpenGL Error] {glError}");
        }
#endif
    }

    /// <inheritdoc/>
    public override void Resize(SceneContext context, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Resize(context, width, height);
        _cameraRig?.Resize(width, height);
    }

    /// <summary>Opens the forge window; the one entry point for every forge context (<see cref="ForgeStation.Open"/>).</summary>
    /// <returns><see langword="true"/> when the window is open; <see langword="false"/> when no forge station is in reach.</returns>
    public bool OpenForgeWindow() => _forge?.Open() == true;

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inventoryInput.AttachHud(null);
            _hudRenderer?.Dispose();
            _hudRenderer = null;
            _worldRenderer?.Dispose();
            _worldRenderer = null;
        }

        base.Dispose(disposing);
    }

    /// <summary>Gets whether the screen says the local world is being saved: leaving it has taken over a second.</summary>
    internal bool IsShowingSavingNotice => _pendingLogoutTask is not null && _flow.Target.IsSingleplayer && _pendingLogoutSeconds > 1f;

    private void RenderPendingLogout(SceneContext context, SpriteBatch spriteBatch)
    {
        if (!this.IsShowingSavingNotice || _hudRenderer is null)
        {
            return;
        }

        context.Device.SetClearColor(new Vector4(0.04f, 0.06f, 0.11f, 1f));
        context.Device.Clear(Silk.NET.OpenGL.ClearBufferMask.ColorBufferBit | Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit);
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: ScreenProjection.TopLeft(context.WindowWidth, context.WindowHeight));
        RectangleF screen = new(0f, 0f, context.WindowWidth, context.WindowHeight);
        UiText.DrawCenteredText(
            spriteBatch, _hudRenderer.Font, GameText.Get("login.saving_world"), in screen, UiPalette.TextWarm, UiPalette.TextOutline, 1.15f);
        spriteBatch.End();
    }

    private void PollPendingLogout(SceneContext context)
    {
        if (_pendingLogoutTask is null || !_pendingLogoutTask.IsCompleted)
        {
            return;
        }

        Task completed = _pendingLogoutTask;
        _pendingLogoutTask = null;
        try
        {
            completed.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Proceed cleanly back to the start screen.
        }

        StartScene? next = null;
        try
        {
            next = new StartScene(_flow);
            context.Scenes.ChangeScene(next, transitionDuration: 0.16f);
            next = null;
        }
        finally
        {
            next?.Dispose();
        }
    }

    private void FlushSessionFeeds()
    {
        if (_flow.Notice.Take() is { } fileNotice)
        {
            _hudRenderer!.PushNotification(fileNotice, NoticeTone.Warning);
        }

        _dirtyChunksScratch.Clear();
        _session.DrainDirtyChunks(_dirtyChunksScratch);
        for (int i = 0; i < _dirtyChunksScratch.Count; i++)
        {
            (int cx, int cy) = _dirtyChunksScratch[i];
            _worldRenderer!.InvalidateChunk(cx, cy);
            _hudRenderer!.InvalidateMinimapChunk(cx, cy);
        }

        _dirtyChunksScratch.Clear();
        _meshChunksScratch.Clear();
        _session.DrainChangedChunks(_dirtyChunksScratch, _meshChunksScratch);
        for (int i = 0; i < _dirtyChunksScratch.Count; i++)
        {
            (int cx, int cy) = _dirtyChunksScratch[i];
            _hudRenderer!.InvalidateMinimapChunk(cx, cy);
        }

        for (int i = 0; i < _meshChunksScratch.Count; i++)
        {
            (int cx, int cy) = _meshChunksScratch[i];
            _worldRenderer!.InvalidateMesh(cx, cy);
        }

        while (_screenshots.TryTakeNotice(out HudNotice picture))
        {
            _hudRenderer!.PushNotification(picture.Text, picture.Tone);
        }

        _notificationsScratch.Clear();
        _session.DrainHudNotifications(_notificationsScratch);
        for (int i = 0; i < _notificationsScratch.Count; i++)
        {
            _hudRenderer!.PushNotification(_notificationsScratch[i].Text, _notificationsScratch[i].Tone);
            _sound?.OnNotification();
        }
    }

    private void ApplyZoomPreset(int preset)
    {
        if (_cameraRig is null)
        {
            return;
        }

        float zoom = preset switch
        {
            0 => 1.55f,
            2 => 2.40f,
            _ => 1.95f,
        };
        _cameraRig.SetZoom(zoom);
    }



    /// <summary>Gets whether an NPC archetype trades (the village and sanctuary traders, ADR-025).</summary>
    private bool IsTraderNpc(in RemoteEntityView entity) =>
        entity.Kind == EntityKind.Npc && (_session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Trader) != 0;

    private void OnCharacterReceived(char ch) => _textEntry?.Receive(ch);

    private void OnEditingKeyTyped(EditingKeyPress press) => _textEntry?.Press(press);


    // The buttons drawn over the world. A hidden HUD has none, so its click is the world's.
    private bool HandleHudButtons(in DesktopInputFrame input, int width, int height) =>
        _hudState.IsVisible &&
        ((input.LeftClickPressed && _hudRenderer?.RiftRunDisplay.HandleRiftRunClick(_session, input.MouseScreenPosition, width) == true) ||
        (input.LeftClickPressed && _hudRenderer?.TowerRunDisplay.HandleTowerRunClick(_session, input.MouseScreenPosition, width) == true) ||
        (!_hudState.IsSingleplayer &&
            (_party?.HandleHudClick(in input, width, height) == true ||
            _guildWars?.HandleHudClick(in input, width, height) == true ||
            _duels?.HandleHudClick(in input, width, height) == true ||
            _playerTrade?.HandleHudClick(in input, width, height) == true)) ||
        this.HandleTreasureClick(in input, width, height));

    // The server's countdown: the ring draws itself over it.
    // A click on the hunt's card must not also swing at the world behind it.
    private bool HandleTreasureClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed || _hudRenderer is null || _session is null)
        {
            return false;
        }

        UiScaleState ui = _hudRenderer.UiScale;
        ui.Resize(width, height);
        return _treasure.HandleClick(
            ui.ToCanvas(input.MouseScreenPosition),
            ui.CanvasWidth,
            _hudRenderer.GetTreasureTrackerTop(ui.CanvasWidth),
            _session.Treasure.View,
            _hudState.FrameTime,
            _session.Treasure.TryDig,
            _session.Treasure.TryGiveUp);
    }

    private Vector2 AutoWalk(float x, float y, float seconds)
    {
        _autoWalked += seconds;
        return _autoWalked <= _options.AutoWalkSeconds ? new Vector2(x, y) : Vector2.Zero;
    }
}
