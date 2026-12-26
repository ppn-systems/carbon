// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Gameplay;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.InWorld;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Primary playable 2.5D MMORPG world scene orchestrating input polling, <see cref="IWorldSession"/> updates,
/// <see cref="CameraRig2D"/> tracking, <see cref="WorldSceneRenderer"/> passes, <see cref="HudOverlayRenderer"/> HUD/Minimap,
/// modal routing, telemetry, and capture hooks.
/// </summary>
public sealed class WorldGameplayScene : GameScene, IKeyCaptureHost
{
    private readonly MenuFlow _flow;
    private SceneSound? _sound;
    private readonly IWorldSession _session;
    private readonly AutoAttackDriver _autoAttack = new();
    private readonly DesktopOptions _options;
    private readonly Camera2D _camera;
    private readonly ScreenshotKeeper _screenshots;

    private CameraRig2D? _cameraRig;
    private WorldSceneRenderer? _worldRenderer;
    private HudOverlayRenderer? _hudRenderer;
    private readonly WindowKeyboard _windowKeyboard = new();
    private HudUiState _hudState = new(); // the HUD's window state; the renderer only reads it (audit OOP-3)
    private readonly PressOwners _presses = new();
    private PointerOverHud? _pointer;
    private ArenaGroundFeed? _arenaGround;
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
    private readonly WorldExit _exit;
    private SessionFeeds? _feeds;
    private WindowSync? _sync;
    private HeroFollow? _follow;
    private WorldPicture? _picture;
    private float _autoWalked;

    private Vector2 _mouseScreenPosition;
    private Vector2 _mouseWorldPosition;
    private int _frameCount;
    private readonly InventoryInputController _inventoryInput;
    private readonly InteractionController _interaction;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Carbon.Graphics.Windowing.Abstractions.IInputState? _boundTextInput;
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
        _exit = new WorldExit(flow);
        _worldToScreen = world => _camera.WorldToScreen(in world);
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
    private bool Listens => _hudRenderer?.Flight.CoversWorld != true;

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
        _hudRenderer = new HudOverlayRenderer(context.Device, _options.MapsDirectory, _worldRenderer.VectorArt, _hudState, _flow.Ui, _flow.Files);
        _hudRenderer.Map.Place = _flow.Target.PlayPlace;
        _hudRenderer.Surface.Window = _flow.Window;
        if (_flow.Audio is not null)
        {
            _sound = new SceneSound(_flow.Audio, _session, _camera, _worldRenderer);
            _hudRenderer.SettingsWindow.Widget.Audio.Devices = _flow.Audio.OutputDevices;
        }

        _inventoryInput.AttachHud(_hudRenderer.InventoryInput);
        _sync = new WindowSync(_session, _hudRenderer, _options, cue => _sound?.Director.OnPlayerTradeCue(cue));
        _arenaGround = new ArenaGroundFeed(_session, _hudState);
        _sound?.Hear(_hudRenderer, _sync);

        _worldCapture = _flow.Capture?.CreateWorldCapture(_session, _hudRenderer, _options);
        _forge = new ForgeStation(_session, _hudState.Windows, _hudRenderer.ForgeWindow, _inventoryInput, _options);
        _hotkeys = new GameplayHotkeyRouter(_session, _hudRenderer, _hudState, _inventoryInput, _forge.Toggle);
        _worldInput = new WorldInteractionInput(_session, _hudRenderer, _inventoryInput, _interaction, _sync.Traders,
            new WindowOpener(_session, _hudRenderer, this.OpenForgeWindow));
        _modalRouter = new WorldModalInputRouter(
            _session,
            _hudRenderer,
            _hudState,
            _inventoryInput,
            _options,
            _flow,
            this.ApplyZoomPreset,
            _exit.Begin);
        _windowInput = new OpenWindowInput(_session, _hudRenderer.Input, _hudState, _modalRouter);
        _hotbarKeys = new HotbarKeys(_session, _hudRenderer.InventoryTab, _hudState, _inventoryInput);
        _hudRenderer.ForgeWindow.IsPreview = _options.ForgePreview is not null || _options.EnchantPreview is not null;
        _chatInput = new ChatInput(_session, _hudRenderer.Elements.Chat, _hudRenderer.SocialWindow, _hudState, _sync.Duels, _sync.GuildWars, _sync.Party);
        _accountPassword = new AccountPasswordInteraction(_hudRenderer, _flow);
        _textEntry = new TextEntry(_session, _hudState, _hudRenderer.SettingsWindow, _hudRenderer.Input, _hudRenderer.Settings);
        _pointer = new PointerOverHud(_session, _hudRenderer);
        _hudButtons = new HudButtonPresses(_session, _hudRenderer, _sync.Treasure, _sync.Party, _sync.GuildWars, _sync.Duels, _sync.TradeRequests, _sync.TargetFrame);
        _flight = new CreativeFlight(_session, _hudRenderer.Toasts.Push, _hudState, _options);
        _follow = new HeroFollow(_session, _options, _cameraRig, _worldRenderer, _hudRenderer);
        _feeds = new SessionFeeds(_session, _flow.Notice, _screenshots, _worldRenderer, _hudRenderer, _sound?.Director);
        _picture = new WorldPicture(_session, _options, _worldRenderer, _hudRenderer, _cameraRig, _interaction, _arenaGround);
        if (!_options.MacroView)
        {
            this.ApplyZoomPreset(_hudRenderer.Settings.Display.CameraZoomPreset);
        }

        _worldRenderer.EnsureWorldBound(_session);

        _cameraRig.SnapTo(CameraStart.Of(_options, _session.ChunkWorld, _session.LocalPlayerInterpolatedPosition));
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
        _follow?.Release(context.Window);

        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);

        if (_exit.IsLeaving)
        {
            _exit.Advance(context, (float)dt);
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
                _sync!.StepFurnace(_frameCount, (float)dt);
            }

            // An offer can be answered for this player meanwhile; its buttons go with it.
            _sync!.StepOffers(_frameCount);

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
            _hudRenderer.SettingsWindow.Widget.Mods.State.Load(
                _options.ResolveEffectiveModsDirectory(),
                _session.ServerModAssets?.ServerMods ?? [],
                _session.IsConnected);
        }

        _sync!.Step(_frameCount, (float)dt);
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
            _hudRenderer?.InventoryTab.Dialog.Close();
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
        _feeds!.Flush();
        if (end == FrameEnd.DeathScreen)
        {
            _hudRenderer!.Map.FollowDeath(_session);
        }
        else if (end == FrameEnd.Living)
        {
            _follow!.Follow(context.Window, (float)dt);
        }

        _sound?.Play(_hudState, (float)dt);
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (_exit.IsLeaving)
        {
            if (_exit.IsShowingSavingNotice && _hudRenderer is not null)
            {
                _exit.Draw(context, spriteBatch, _hudRenderer.WorldFontSet.Ui);
            }

            return;
        }

        if (_picture is null || _hudRenderer is null || !_session.IsReady)
        {
            return;
        }

        _picture.Draw(context, spriteBatch, (float)dt, _mouseScreenPosition, _mouseWorldPosition);
        LuckyWheelSounds.Play(_hudRenderer.LuckyWheelWindow, _flow.Audio);

        base.Render(context, spriteBatch, dt);
        _screenshots.AfterDraw(context.Window.Device.Gl, context.Window.Width, context.Window.Height);

        _frameCount++;
        _worldCapture?.AfterFrame(
            context,
            _frameCount,
            _sync!.IsCaptureWaiting(_frameCount),
            _session.RemoteEntities,
            _session.LocalWater,
            _worldToScreen,
            _session.Death.View is not null);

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

    /// <summary>Gets whether the screen says the local world is being saved (tests).</summary>
    internal bool IsShowingSavingNotice => _exit.IsShowingSavingNotice;

    private void ApplyZoomPreset(int preset) => _cameraRig?.SetZoom(ZoomPreset.ZoomOf(preset));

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
