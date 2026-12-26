// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Gameplay;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Automation;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Ui.Skin;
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
    private readonly List<(int ChunkX, int ChunkY)> _tileChunksScratch = new(4);
    private readonly List<HudNotice> _notificationsScratch = new(16);

    private CameraRig2D? _cameraRig;
    private readonly BossEntranceLean _bossLean = new();
    private WorldSceneRenderer? _worldRenderer;
    private HudOverlayRenderer? _hudRenderer;
    private readonly WindowKeyboard _windowKeyboard = new();
    private HudUiState _hudState = new(); // the HUD's window state; the renderer only reads it (audit OOP-3)
    private TradeAutomation? _tradeAutomation;
    private FurnaceAutomation? _furnaceAutomation;
    private NearbyStorage? _nearbyStorage;
    private MailAutomation? _mailAutomation;
    private TradeRequests? _tradeRequests;
    private PlayerTradeCaptureAutomation? _playerTradeAutomation;
    private PlayerTargetFrame? _targetFrame;
    private readonly TreasureInteraction _treasure = new();
    private DuelInteraction? _duels;
    private readonly PressOwners _presses = new();
    private PointerOverHud? _pointer;
    private ArenaGroundFeed? _arenaGround;
    private GuildWarInteraction? _guildWars;
    private PartyInteraction? _party;
    private RepairAutomation? _repairAutomation;
    private IWorldSceneCapture? _worldCapture;
    private GameplayHotkeyRouter? _hotkeys;
    private WorldInteractionInput? _worldInput;
    private WorldModalInputRouter? _modalRouter;
    private OpenWindowInput? _windowInput;
    private HotbarKeys? _hotbarKeys;
    private ChatInput? _chatInput;
    private HudButtonPresses? _hudButtons;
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

    /// <summary>Gets the renderer of the world (tests).</summary>
    internal WorldSceneRenderer? WorldRenderer => _worldRenderer;

    // What only one way of ending a frame does, between the session's news and the sounds.
    private enum FrameEnd
    {
        Covered,
        DeathScreen,
        Living,
    }

    // Whether the world and the HUD hear the player: not while the flight covers them.
    private bool Listens => _hudRenderer?.FlightCoversWorld != true;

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
            _hudRenderer.ForgeWindow.Vfx.SfxCue += _sound.OnForgeCue;
            _hudRenderer.AudioDevices = _flow.Audio.OutputDevices;
        }
        _inventoryInput.AttachHud(_hudRenderer);
        _repairAutomation = new RepairAutomation(_session, _hudRenderer.RepairWindow, _options);
        _furnaceAutomation = new FurnaceAutomation(_session, _options);
        _nearbyStorage = new NearbyStorage(_session, _hudRenderer);
        _mailAutomation = new MailAutomation(_session, _hudRenderer.MailWindow, _options);
        _tradeRequests = new TradeRequests(_session, _hudRenderer, TimeProvider.System, cue => _sound?.OnPlayerTradeCue(cue));
        _playerTradeAutomation = new PlayerTradeCaptureAutomation(_session, _hudRenderer, _options.PlayerTradeAuto, TimeProvider.System);
        _targetFrame = new PlayerTargetFrame(_session, _hudRenderer);
        if (_sound is not null)
        {
            _hudRenderer.PlayerTradeWindow.SfxCue += _sound.OnPlayerTradeCue;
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
        TraderSearch traders = new(_session);
        _tradeAutomation = new TradeAutomation(_session, _hudRenderer.TradeWindow, traders, _options);
        _forge = new ForgeStation(_session, _hudState.Windows, _hudRenderer.ForgeWindow, _inventoryInput, _options);
        _hotkeys = new GameplayHotkeyRouter(_session, _hudRenderer, _hudState, _inventoryInput, _forge.Toggle);
        _worldInput = new WorldInteractionInput(_session, _hudRenderer, _inventoryInput, _interaction, traders,
            new WindowOpener(_session, _hudRenderer, this.OpenForgeWindow));
        _modalRouter = new WorldModalInputRouter(
            _session,
            _hudRenderer,
            _hudState,
            _inventoryInput,
            _options,
            _flow,
            this.ApplyZoomPreset,
            task => _pendingLogoutTask = task);
        _windowInput = new OpenWindowInput(_session, _hudRenderer.Input, _hudState, _modalRouter);
        _hotbarKeys = new HotbarKeys(_session, _hudRenderer.InventoryTab, _hudState, _inventoryInput);
        _hudRenderer.ForgeWindow.IsPreview = _options.ForgePreview is not null || _options.EnchantPreview is not null;
        _chatInput = new ChatInput(_session, _hudRenderer.ChatPanel, _hudRenderer.SocialWindow, _hudState, _duels, _guildWars, _party);
        _accountPassword = new AccountPasswordInteraction(_hudRenderer, _flow);
        _textEntry = new TextEntry(_session, _hudState, _hudRenderer.SettingsWindow, _hudRenderer.Input, _hudRenderer.Settings);
        _pointer = new PointerOverHud(_session, _hudRenderer);
        _hudButtons = new HudButtonPresses(_session, _hudRenderer, _treasure, _party, _guildWars, _duels, _tradeRequests, _targetFrame);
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
        bool listens = this.Listens;
        // Whose this frame's mouse buttons are is decided before anyone reads them.
        KeyBindings keys = _hudRenderer.Settings.Keys.Bindings;
        MouseSnapshot mouse = context.Input.Mouse;
        PressShare share = _presses.Decide(mouse, keys, _pointer!.PlaceOf(mouse.Position, context.WindowWidth, context.WindowHeight));
        if (share.DismissesMenus && listens)
        {
            _hudRenderer.CloseMenus();
        }

        DesktopInputFrame input = DesktopInputController.Poll(context.Input, keys, share);
        _hudState.PointerDown = input.LeftMouseDown;
        input = listens ? input : CoveredInput.Of(in input);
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
        if (listens && _session.Death.View is null && _hudRenderer.SettingsWindow.PollKeyCapture(context.Input, context.WindowWidth, context.WindowHeight))
        {
            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.Covered);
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
            if (_hudState.Windows.HasOpen)
            {
                _hudState.Windows.CloseAll();
                _inventoryInput.ResetDragState();
                _hudRenderer.SettingsWindow.ReleaseSlider();

                // The frame ends here, so tell the server now rather than after the respawn.
                _hudRenderer.FurnaceWindow.Sync(_session, (float)dt);
                _furnaceAutomation?.Step(_frameCount);
            }

            // An offer can be answered for this player meanwhile; its buttons go with it.
            if (!_hudState.IsSingleplayer)
            {
                _guildWars?.Sync(_frameCount);
                _party?.Sync(_frameCount);
            }

            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.DeathScreen);
            return;
        }

        _accountPassword!.Update(in input, (float)dt);
        bool wasSettingsOpen = _hudRenderer.SettingsWindow.IsOpen;
        _hotkeys!.RouteEscape(in input);
        _modalRouter!.SaveModChoicesOnLeave();
        // A held slider follows the pointer, and is written once its window is gone, whichever way it went.
        _hudRenderer.SettingsWindow.HoldSlider(context.Input, context.WindowWidth, context.WindowHeight);
        if (!wasSettingsOpen && _hudRenderer.SettingsWindow.IsOpen)
        {
            _hudRenderer.ModSettings.Load(
                _options.ResolveEffectiveModsDirectory(),
                _session.ServerModAssets?.ServerMods ?? [],
                _session.IsConnected);
        }

        _hudRenderer.TradeWindow.Sync(_session, (float)dt);
        _tradeAutomation?.Step(_frameCount);
        _hudRenderer.FurnaceWindow.Sync(_session, (float)dt);
        _furnaceAutomation?.Step(_frameCount);
        _nearbyStorage?.Sync();
        _hudRenderer.ChestWindow.Sync(_session, (float)dt);
        if (!_hudState.IsSingleplayer)
        {
            _hudRenderer.GuildVaultWindow.Sync(_session, (float)dt);
            _hudRenderer.AuctionWindow.Sync(_session, (float)dt);
        }

        _hudState.TreasureConfirmingGiveUp = _treasure.IsConfirmingGiveUp(_hudState.FrameTime);
        _hudRenderer.BountyBoardWindow.Sync(_session, (float)dt);
        _hudRenderer.MailWindow.Sync(_session, (float)dt);
        _mailAutomation?.Automate(_frameCount);
        if (!_hudState.IsSingleplayer)
        {
            _targetFrame?.Prune();
            _hudRenderer.PlayerTradeWindow.Sync(_session, (float)dt);
            _tradeRequests?.Sync(_hudRenderer.PlayerTradeWindow.Held);
            _playerTradeAutomation?.Step(_frameCount, _hudRenderer.PlayerTradeWindow.Held);
            _duels?.Sync(_frameCount);
            _guildWars?.Sync(_frameCount);
            _party?.Sync(_frameCount);
            _riftAutomation?.Step(_frameCount);
        }

        _repairAutomation?.Step(_frameCount);
        _hudRenderer.RepairWindow.Sync(_session, (float)dt);
        if (listens)
        {
            _textEntry?.Step(context.Input.Keyboard, (float)dt);
        }

        _inventoryInput.RepeatDialogStep(in input, context.WindowWidth, context.WindowHeight, (float)dt);

        // One target per frame: the E prompt is drawn over it and E acts on it (InteractionController).
        _ = _interaction.Refresh();
        // A hidden HUD draws no window, so none takes input from the player who cannot see it.
        if (_hudRenderer.SettingsWindow.IsOpen && _hudState.IsVisible)
        {
            _ = _hudRenderer.SettingsWindow.HandleSettingsScroll(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            _modalRouter!.HandleSettingsModalClick(in input, context.WindowWidth, context.WindowHeight);
            if (listens)
            {
                _modalRouter.HandleModsPageKeys(context.Input, context.WindowWidth, context.WindowHeight);
            }

            // Another window's key switches to it from the pause menu too; the HUD stays as it is under a menu.
            _hotkeys!.RouteToggles(input with { ToggleHudPressed = false });
            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.Covered);
            return;
        }

        bool chatUsedClick = _chatInput!.Route(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        if (input.LeftClickPressed && _hudState.Windows.HasOpen && _hudState.IsVisible)
        {
            _flow.Audio?.Click();
        }

        _hotkeys!.RouteToggles(in input);
        _worldInput!.TrackMoveDirection(input.MoveDirection);

        _forge!.StartPreviewOnce();

        // A capture opens a window away from its station or character (CARBON_CAPTURE_MODAL), so nothing puts it away.
        if (_options.CaptureModal.Length == 0)
        {
            _hudState.Windows.CloseOutOfReach(_session);
        }

        _hudRenderer.RiftWindow.Sync(_session, (float)dt);

        _modalRouter!.HandleScrollWheel(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);

        _hotbarKeys!.Handle(in input, context.WindowWidth, context.WindowHeight);

        if (_hudRenderer?.InventoryTab.IsShowing != true)
        {
            _hudRenderer?.InventoryDialog.Close();
        }

        // A covered frame is nobody's: its released buttons would end a drag or a build.
        if (listens && !_windowInput!.Handle(in input, context.WindowWidth, context.WindowHeight) &&
            !_hudState.Chat.InputLine.IsTyping && !chatUsedClick &&
            !_hudButtons!.Handle(in input, context.WindowWidth, context.WindowHeight))
        {
            _worldInput!.Handle(in input, _mouseWorldPosition, context.WindowWidth, context.WindowHeight);
        }

        if (listens && _hudState.IsVisible)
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

        if (listens && _options.AutoAttackSeconds > 0f)
        {
            _autoAttack.Update((float)dt, _options.AutoAttackSeconds, _session, _session);
        }

        Vector2 move = !listens || _hudState.IsCapturingText
            ? Vector2.Zero
            : (_options.AutoWalk is (float awx, float awy) ? this.AutoWalk(awx, awy, (float)dt) : input.MoveDirection);
        if (_worldCapture is not null)
        {
            move = _worldCapture.SteerMovement(move, _session.RemoteEntities, _session.LocalPlayerInterpolatedPosition);
        }
        bool sprint = !_hudState.IsCapturingText && input.Sprint;
        bool jump = _flight!.Jump(in input, (float)dt);

        this.EndFrame(context, dt, move, sprint, FrameEnd.Living, jump);
    }

    // Every frame of the world ends here: the session moves, its changes and notices are taken, the sounds play.
    private void EndFrame(SceneContext context, double dt, Vector2 move, bool sprint, FrameEnd end, bool jump = false)
    {
        _session.Update(dt, move, sprint, jump);
        this.FlushSessionFeeds();
        if (end == FrameEnd.DeathScreen)
        {
            _hudRenderer!.FollowDeath(_session);
        }
        else if (end == FrameEnd.Living)
        {
            this.FollowHero(context, (float)dt);
        }

        this.PlaySounds(dt);
    }

    // A living frame shows where the hero went: the telemetry, the explored map and the camera follow.
    private void FollowHero(SceneContext context, float dt)
    {
        Vector2 playerPos = _session.LocalPlayerInterpolatedPosition;
        float tileSize = _session.ChunkWorld.TileSize;
        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);

        _telemetry.Update(context.Window, _session, _session, _worldRenderer!.VectorArt, ptx, pty, _evictDistantMeshes);
        _hudRenderer!.UpdateExploration(_session, dt, _options.CaptureFrames > 0 || _options.AutoExit ? int.MaxValue : 4);

        bool inside = _worldRenderer.TryGetBuildingAt(playerPos, out RectangleF room);
        float rateDt = _options.CaptureFrames > 0 ? 1f / 15f : dt;
        _cameraRig!.Update(playerPos, inside, in room, rateDt);
        _bossLean.Apply(_camera!, playerPos, _session.RemoteEntities, tileSize, !inside && !_worldRenderer.Feel.ReduceMotion, rateDt);
    }

    // Every frame that shows the world sounds it, under the death screen and the pause menu too.
    private void PlaySounds(double dt)
    {
        if (_sound is not null)
        {
            WorldSoundFrame soundFrame = _soundProbe.Read(_session, _hudState, _camera.Position, _worldRenderer!.NightFactor > 0.5f, _worldRenderer.RainIntensity, _worldRenderer.Feel.ReduceMotion);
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
            new FrameStep(context.WindowWidth, context.WindowHeight, frameDt, _options.TimeScale),
            spriteBatch,
            new AimInput(_mouseWorldPosition, _hudState.BuildPalette),
            new OverlayText(
                _hudRenderer.WorldFontSet,
                _hudRenderer.Settings.Display.ShowCombatNumbers,
                _hudRenderer.Settings.Display.ShowRealmTitles));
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
                _tradeAutomation?.IsCaptureWaiting(_frameCount) == true || _repairAutomation?.IsCaptureWaiting(_frameCount) == true ||
                _furnaceAutomation?.IsCaptureWaiting(_frameCount) == true || _playerTradeAutomation?.IsCaptureWaiting(_frameCount) == true ||
                _duels?.IsCaptureWaiting(_frameCount) == true || _guildWars?.IsCaptureWaiting(_frameCount) == true ||
                _party?.IsCaptureWaiting(_frameCount) == true || _riftAutomation?.IsCaptureWaiting(_frameCount) == true ||
                _mailAutomation?.IsCaptureWaiting(_frameCount) == true;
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

    /// <summary>Opens the forge window from the world (<see cref="ForgeStation.Open"/>).</summary>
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
        _tileChunksScratch.Clear();
        _session.DrainChangedChunks(_dirtyChunksScratch, _meshChunksScratch, _tileChunksScratch);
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

        for (int i = 0; i < _tileChunksScratch.Count; i++)
        {
            (int cx, int cy) = _tileChunksScratch[i];
            _worldRenderer!.InvalidateMesh(cx, cy, ownTile: true);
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

    private void OnCharacterReceived(char ch)
    {
        if (this.Listens)
        {
            _textEntry?.Receive(ch);
        }
    }

    private void OnEditingKeyTyped(EditingKeyPress press)
    {
        if (this.Listens)
        {
            _textEntry?.Press(press);
        }
    }

    private Vector2 AutoWalk(float x, float y, float seconds)
    {
        _autoWalked += seconds;
        return _autoWalked <= _options.AutoWalkSeconds ? new Vector2(x, y) : Vector2.Zero;
    }
}
