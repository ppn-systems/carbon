// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.CaptureHooks;
using Carbon.App.Diagnostics;
using Carbon.App.Gameplay;
using Carbon.App.Gameplay.Audio;
using Carbon.App.Gameplay.Duels;
using Carbon.App.Gameplay.Input;
using Carbon.App.Gameplay.Input.HudPresses;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Gameplay.Trade;
using Carbon.App.Gameplay.Treasure;
using Carbon.App.Gameplay.Underworld;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Input;
using Carbon.App.Menu;
using Carbon.App.Menu.ModPacks;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Capture;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.World;
using Carbon.App.Scenes.InWorld;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Scenes;

/// <summary>
/// Primary playable 2.5D MMORPG world scene orchestrating input polling, <see cref="IWorldSession"/> updates,
/// <see cref="CameraRig2D"/> tracking, <see cref="WorldSceneRenderer"/> passes, <see cref="HudOverlay"/> HUD/Minimap,
/// modal routing, telemetry, and capture hooks.
/// </summary>
public sealed class WorldGameplayScene : GameScene, IKeyCaptureHost
{
    private readonly MenuFlow _flow;
    private SceneSound? _sound;
    private DreadWatch? _dread;
    private readonly IWorldSession _session;
    private readonly AutoAttackDriver _autoAttack = new();
    private readonly AutoRestDriver _autoRest = new();
    private readonly DesktopOptions _options;
    private readonly Camera2D _camera;
    private readonly ScreenshotKeeper _screenshots;

    private CameraRig2D? _cameraRig;
    private WorldSceneRenderer? _worldRenderer;
    private HudOverlay? _hudOverlay;
    private readonly WindowKeyboard _windowKeyboard = new();
    private readonly RevealPresses _revealPresses = new();
    private HudState _hudState = new(); // the HUD's window state; the HUD only reads it (audit OOP-3)
    private readonly PressOwners _presses = new();
    private PointerOverHud? _pointer;
    private ArenaGroundFeed? _arenaGround;
    private IWorldSceneCapture? _worldCapture;
    private GameplayHotkeyRouter? _hotkeys;
    private WorldInteractionInput? _worldInput;
    private PauseMenu? _pauseMenu;
    private ModChoiceOnLeave? _modChoices;
    private WheelInput? _wheel;
    private HotbarKeys? _hotbarKeys;
    private ChatInput? _chatInput;
    private HudButtonPresses? _hudButtons;
    private AccountPasswordInteraction? _accountPassword;
    private CreativeFlight? _flight;
    private readonly WorldExit _exit;
    private Action? _leave;
    private SessionFeeds? _feeds;
    private readonly TreasureInteraction _treasure = new();
    private PlayerFeatures? _players;
    private WindowSync? _sync;
    private HeroFollow? _follow;
    private WorldPicture? _picture;
    private ScenePause? _pause;
    private float _autoWalked;

    private Vector2 _mouseScreenPosition;
    private Vector2 _mouseWorldPosition;
    private int _frameCount;
    private readonly InteractionController _interaction;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Carbon.Graphics.Windowing.Input.IInputState? _boundTextInput;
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
        Camera2D camera = flow.Stage.Camera;
        _session = session;
        _options = options;
        _screenshots = new ScreenshotKeeper(new PictureFolder(options.Paths.PicturesFolder));
        _interaction = new InteractionController(
            _session,
            _session.Travel,
            _session,
            _session,
            _session,
            _session.Quests,
            new InteractionRequests(_session, _session.Building, _session.Smelting, _session.Storage, _session.Trading, _session.Mail, _session.Social));
        _camera = camera;
        _exit = new WorldExit(flow);
        _worldToScreen = world => _camera.WorldToScreen(in world);
    }

    /// <summary>Gets the HUD's window state (tests).</summary>
    internal HudState HudState => _hudState;

    /// <summary>Gets the dread of the hero, once the scene has loaded.</summary>
    internal IHeroDread? HeroDread => _dread;

    internal HudOverlay? HudOverlay => _hudOverlay;

    /// <summary>Gets the buttons over the world (tests).</summary>
    internal HudButtonPresses? HudButtons => _hudButtons;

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
    private bool Listens => _hudOverlay?.Flight.CoversWorld != true;

    // A death takes the frame back from the waiting row, so it waits for nothing then.
    bool IKeyCaptureHost.IsCapturingKey => _session.Death.View is null && _hudOverlay?.SettingsWindow.IsCapturingKey == true;

    /// <summary>Gets the HUD's UI settings (tests).</summary>
    internal UiSettings Settings => _hudOverlay!.Settings;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);

        _ = _flow.Stage.Mods.PollModAssetRefresh();
        _cameraRig = new CameraRig2D(_camera, _options.View.MacroView);
        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        _worldRenderer = new WorldSceneRenderer(context.Device, _options.View, _options.Resources, _flow.Stage.Mods.VectorArt.Value, _flow.Stage.Mods.Roots);
        _appliedModAssetsVersion = _flow.Stage.Mods.ModAssetsVersion;
        _hudState = new HudState
        {
            IsOwnWorld = _flow.Entrance.Target.IsOwnWorld,
            LocalCheatsEnabled = _flow.Entrance.Target.IsOwnWorld && _flow.Entrance.Target.ActiveLocalWorld?.AllowCheats == true,
            LocalCheatsNever = _flow.Entrance.Target.ActiveLocalWorld?.Rules.AllowsCheats == false,
            LocalCheatsUsed = _flow.Entrance.Target.IsOwnWorld && (_flow.Entrance.Target.ActiveLocalWorld?.CheatsUsed == true || _flow.Entrance.Target.ActiveLocalWorld?.AllowCheats == true),
        };
        _hudOverlay = new HudOverlay(_session, context.Device, new HudStores(_options.Paths.MapsDirectory, _options.Resources, _flow.Files), _worldRenderer.VectorArt, _hudState, _flow.Stage.Ui);
        _hudOverlay.Map.Place = _flow.Entrance.Target.PlayPlace;
        _hudOverlay.Surface.Window = _flow.Stage.Window;
        _hudOverlay.Surface.Link = _session;
        _hudOverlay.Surface.OpenLogFolder = _flow.Stage.OpenLogFolder;
        _hudOverlay.Surface.CopyText = text => context.Window.TrySetClipboard(text);
        if (_flow.Stage.Audio is not null)
        {
            _sound = new SceneSound(_flow.Stage.Audio, new WorldSoundProbe(_session), _session, _camera, _worldRenderer);
            _hudOverlay.SettingsWindow.Widget.Audio.Devices = _flow.Stage.Audio.OutputDevices;
        }

        // Its chances are the run's own: never the seed of the world (ADR-026).
        _dread = new DreadWatch(_session, _session, _session, _session, unchecked((uint)Environment.TickCount));
        _players = new PlayerFeatures(_session, _hudOverlay, _options.Automation, cue => _sound?.Director.OnPlayerTradeCue(cue));
        _arenaGround = new ArenaGroundFeed(_session, _hudState);
        _sound?.Hear(_hudOverlay, _players.Duels);

        _worldCapture = _flow.Stage.Capture?.CreateWorldCapture(_hudOverlay);
        _hotkeys = new GameplayHotkeyRouter(_session, _session.Pets, _session, _hudOverlay, _hudState);
        TraderSearch traders = new(_session, _session, _session.Trading);
        _sync = new WindowSync(_session, _hudOverlay, _players, _treasure, traders, _options.Automation);
        _worldInput = new WorldInteractionInput(_session, _hudOverlay, _interaction, traders,
            new WindowOpener(_session, _session, _session.Auction, _session.Bounties, _hudOverlay));
        LocalWorldSettings localWorld = new(_session, _hudOverlay, _flow.Worlds, _flow.Entrance.Target);
        _pauseMenu = new PauseMenu(_session, _hudOverlay, _flow.Entrance, _flow.Worlds, localWorld, this.ApplyZoomPreset, _exit.Begin);
        _modChoices = new ModChoiceOnLeave(_hudOverlay, new ModChoiceStore(_options.Paths, _session, _session, _flow.Stage.Mods.ReloadLocalModAssets));
        _wheel = new WheelInput(_session, _session.Bag, _hudOverlay);
        _hotbarKeys = new HotbarKeys(_session.Bag, _hudOverlay.InventoryTab, _hudState);
        _hudOverlay.Elements.Chat.Connect(
            new ChatSessionActions(_session.Social, _session.PlayerTrade, _hudState, _players.Duels, _players.GuildWars, _players.Party));
        _chatInput = new ChatInput(
            _hudOverlay.Elements.Chat, _hudOverlay.SocialWindow, _hudState, _session.Social, _session.Chat, _session.Building, _session.Death);
        _accountPassword = new AccountPasswordInteraction(_hudOverlay, _flow.Entrance.SignIns);
        _pointer = new PointerOverHud(_session, _hudOverlay);
        _hudButtons = new HudButtonPresses(_session, _session, _session, _hudOverlay, _treasure,
            new SocialButtonPresses(_players.Party, _players.GuildWars, _players.Duels, _players.TradeRequests, _players.TargetFrame));
        _flight = new CreativeFlight(_session, _session, _hudOverlay.Toasts.Push, _hudState, _options.Automation);
        _follow = new HeroFollow(_session, _session, _session.Death, _options.Automation, _cameraRig, _worldRenderer, _hudOverlay.Map);
        _feeds = new SessionFeeds(new FeedSources(_session, _session.Events), _flow.Entrance.Notice, _screenshots, _worldRenderer, _hudOverlay.Map, _hudOverlay.Toasts, _sound?.Director);
        _picture = new WorldPicture(_session, _options.Automation, _worldRenderer, _hudOverlay, _cameraRig, _interaction, _arenaGround);
        _pause = new ScenePause(
            _flow.Stage, _flow.Worlds, _flow.Options, _flow.Entrance.Target, _session.HoldWorld, _hudOverlay, _sound);
        this.ApplyZoomPreset(_hudOverlay.Settings.Display.CameraZoomPreset);

        _worldRenderer.EnsureWorldBound(_session);

        _cameraRig.SnapTo(CameraStart.Of(_options.View, _session.ChunkWorld, _session.LocalPlayerInterpolatedPosition));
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
        _modChoices?.SaveOnLeave(leavingWorld: true);
        _hudOverlay?.SettingsWindow.ReleaseSlider();
        _follow?.Release(context.Window);
        _pause?.Release();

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

        if (!_session.IsReady || _cameraRig is null || _worldRenderer is null || _hudOverlay is null)
        {
            _pause?.Release();
            return;
        }

        _ = _flow.Stage.Mods.PollModAssetRefresh();
        if (_appliedModAssetsVersion != _flow.Stage.Mods.ModAssetsVersion)
        {
            _appliedModAssetsVersion = _flow.Stage.Mods.ModAssetsVersion;
            _worldRenderer.ReloadModAssets(_flow.Stage.Mods.Roots, _flow.Stage.Mods.VectorArt.Value);
            _hudOverlay.UpdateVectorArt(_worldRenderer.VectorArt);
        }

        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        bool listens = this.Listens;
        // Whose this frame's mouse buttons are is decided before anyone reads them.
        KeyBindings keys = _hudOverlay.Settings.Keys.Bindings;
        MouseSnapshot mouse = context.Input.Mouse;
        PressShare share = _presses.Decide(mouse, keys, _pointer!.PlaceOf(mouse.Position, context.WindowWidth, context.WindowHeight));
        if (share.DismissesMenus && listens)
        {
            _hudOverlay.CloseMenus();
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
        if (listens && _session.Death.View is null && _hudOverlay.SettingsWindow.PollKeyCapture(context.Input, context.WindowWidth, context.WindowHeight))
        {
            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.Covered);
            return;
        }

        input = RevealPresses.ApplyKeys(in input, _hudOverlay, _hudState);
        input = _windowKeyboard.Apply(in input, _session.Death, _hudOverlay, _hudState, context.WindowWidth, context.WindowHeight);

        // Dying closes the chat line: Enter and Escape are not left to a text field behind the death screen.
        if (_hudState.Chat.InputLine.IsTyping && _session.Death.View is not null)
        {
            _hudState.Chat.InputLine.Cancel();
        }

        if (DeathScreenInput.Handle(_session, _session, _hudOverlay, input.ConfirmPressed && !_hudState.IsCapturingText, input.LeftClickPressed, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight, _leave ??= () => _exit.Begin(_flow.Entrance.ReturnToTitleAsync())))
        {
            if (_hudState.Windows.HasOpen)
            {
                _hudState.Windows.CloseAll();
                _hudOverlay.SettingsWindow.ReleaseSlider();
            }

            // The frame ends here, so tell the server now rather than after the respawn, of a view that comes late too.
            _hudState.Windows.LetGoAll();

            // An offer can be answered for this player meanwhile; its buttons go with it.
            _players!.StepOffers(_frameCount);

            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.DeathScreen);
            return;
        }

        // ADR-202 D11: looking on takes what moves the view, and nothing that would act.
        if (_session.Death.IsLookingOn)
        {
            input = LookingOnInput.Of(in input, _hudState.Windows.HasOpen);
        }

        input = _revealPresses.Apply(in input, _hudOverlay, context.WindowWidth, context.WindowHeight);
        _accountPassword!.Update(in input);
        bool wasSettingsOpen = _hudOverlay.SettingsWindow.IsOpen;
        _hotkeys!.RouteEscape(in input);
        _modChoices!.SaveOnLeave();
        // A held slider follows the pointer, and is written once its window is gone, whichever way it went.
        _hudOverlay.SettingsWindow.HoldSlider(context.Input, context.WindowWidth, context.WindowHeight);
        if (!wasSettingsOpen && _hudOverlay.SettingsWindow.IsOpen)
        {
            _modChoices.Load();
        }

        _sync!.Step(_frameCount, (float)dt);
        if (listens)
        {
            _hudOverlay.Typing.Step(context.Input.Keyboard, (float)dt);
        }

        // One target per frame: the E prompt is drawn over it and E acts on it (InteractionController).
        _ = _interaction.Refresh();
        // A hidden HUD draws no window, so none takes input from the player who cannot see it.
        if (_hudOverlay.SettingsWindow.IsOpen && _hudState.IsVisible)
        {
            _ = _hudOverlay.SettingsWindow.HandleSettingsScroll(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            _pauseMenu!.Click(in input, context.WindowWidth, context.WindowHeight);
            if (listens)
            {
                _pauseMenu.HandleModsPageKeys(context.Input, context.WindowWidth, context.WindowHeight);
            }

            // Another window's key switches to it from the pause menu too; the HUD stays as it is under a menu.
            _hotkeys!.RouteToggles(input with { ToggleHudPressed = false });
            this.EndFrame(context, dt, Vector2.Zero, sprint: false, FrameEnd.Covered);
            return;
        }

        bool chatUsedClick = _chatInput!.Route(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        if (input.LeftClickPressed && _hudState.Windows.HasOpen && _hudState.IsVisible)
        {
            _flow.Stage.Audio?.Click();
        }

        _hotkeys!.RouteToggles(in input);
        _worldInput!.TrackMoveDirection(input.MoveDirection);

        // A capture opens a window away from its station or character (CARBON_CAPTURE_MODAL), so nothing puts it away.
        if (_options.Automation.CaptureModal.Length == 0)
        {
            _hudState.Windows.CloseOutOfReach();
        }

        _hudOverlay.RiftWindow.Sync((float)dt);

        _wheel!.Handle(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);

        _hotbarKeys!.Handle(in input, context.WindowWidth, context.WindowHeight);

        if (_hudOverlay?.InventoryTab.IsShowing != true)
        {
            _hudOverlay?.InventoryTab.Question.Close();
        }

        // A covered frame is nobody's: its released buttons would end a drag or a build.
        WindowInput windowInput = WindowFrames.Of(in input, context.WindowWidth, context.WindowHeight, (float)dt, _hudState.IsCapturingText);
        if (listens && !_hudOverlay!.Input.DeliverInput(in windowInput) &&
            !_hudState.Chat.InputLine.IsTyping && !chatUsedClick &&
            !_hudButtons!.Handle(in input, context.WindowWidth, context.WindowHeight))
        {
            _worldInput!.Handle(in input, _mouseWorldPosition, context.WindowWidth, context.WindowHeight);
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

        if (listens && _options.Automation.AutoAttackSeconds > 0f)
        {
            _autoAttack.Update((float)dt, _options.Automation.AutoAttackSeconds, _session, _session.Bag, _session);
        }

        if (listens && _options.Automation.AutoRest)
        {
            _autoRest.Update((float)dt, _session, _session.Growth);
        }

        Vector2 move = !listens || _hudState.IsCapturingText
            ? Vector2.Zero
            : (_options.Automation.AutoWalk is (float awx, float awy) ? this.AutoWalk(awx, awy, (float)dt) : input.MoveDirection);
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
        bool held = _pause!.Step(context.Window);
        _session.Update(dt, move, sprint, jump);
        bool lifting = _worldInput!.TakeAttackHeld();
        if (!held)
        {
            // ADR-208 D3: the contest is played by this frame; a paused world's waits with it.
            _session.Fishing.Advance((float)dt, lifting);
        }

        _feeds!.Flush();
        if (end == FrameEnd.DeathScreen)
        {
            _hudOverlay!.Map.Exploration.FollowDeathInWorld(_session, _session, _session.Death); // ADR-122 D2
        }
        else if (end == FrameEnd.Living)
        {
            _follow!.Follow(context.Window, held ? 0f : (float)dt);
        }

        DreadView dread = this.WatchDread(held ? 0f : (float)dt);
        _sound?.Play(_hudState, dread, (float)dt);
    }

    private DreadView WatchDread(float dt)
    {
        _dread!.Advance(_mouseWorldPosition, dt);
        DreadView seen = _dread.View;
        if (_worldCapture is not null && _session.IsReady)
        {
            seen = _worldCapture.PinDread(seen, _session.LocalPlayerInterpolatedPosition, _session.ChunkWorld.TileSize);
        }

        _worldRenderer!.Dread = seen;
        _hudState.Dread = _dread.Current.Level;
        return seen;
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (_exit.IsLeaving)
        {
            if (_exit.IsShowingSavingNotice && _hudOverlay is not null)
            {
                _exit.Draw(context, spriteBatch, _hudOverlay);
            }

            return;
        }

        if (_picture is null || _hudOverlay is null || !_session.IsReady)
        {
            return;
        }

        // Before the world renders: with motion reduced, a figure changes places without a way between them.
        _session.SetStillFigures(_hudOverlay.Settings.Display.ReduceMotion);
        ChargeAim charge = _worldInput!.ChargeAimAt(_mouseScreenPosition, _mouseWorldPosition, context.WindowWidth, context.WindowHeight);
        _picture.Draw(context, spriteBatch, (float)dt, _mouseScreenPosition, _mouseWorldPosition, charge);
        LuckyWheelSounds.Play(_hudOverlay.LuckyWheelWindow, _flow.Stage.Audio);
        RevealCueSounds.Play(_hudOverlay.Reveal, _flow.Stage.Audio);

        base.Render(context, spriteBatch, dt);
        this.DrawOverlay(context, spriteBatch, dt);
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

        GlFrameErrors.Report(context.Device.Gl);
    }

    // Over the HUD and its windows, at the left foot: above the chat, under the party's frames. A hidden HUD hides it too.
    private void DrawOverlay(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        if (_flow.Stage.Overlay is not { } overlay || !_hudState.IsVisible)
        {
            return;
        }

        HudSurface surface = _hudOverlay!.Surface;
        (_, int width, int height) = surface.ToCanvas(Vector2.Zero, context.WindowWidth, context.WindowHeight);
        DebugOverlayFrame frame = new(
            dt, surface.LeftColumn.Bottom + 8f, ChatPanelLayout.GetPanelRect(width, height).Y - 8f, InWorld: true, surface.QualityInUse);
        float scale = surface.Resources.UiScale.Scale;
        Matrix4x4 projection = ScreenProjection.TopLeft(context.WindowWidth / scale, context.WindowHeight / scale);
        overlay.Draw(context.Device, spriteBatch, surface.Resources.UiSkin, surface.Resources.ActiveHudFontSet.Caption, in projection, in frame);
    }

    /// <inheritdoc/>
    public override void Resize(SceneContext context, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Resize(context, width, height);
        _cameraRig?.Resize(width, height);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hudOverlay?.Dispose();
            _hudOverlay = null;
            _worldRenderer?.Dispose();
            _worldRenderer = null;
        }

        base.Dispose(disposing);
    }

    /// <summary>Gets whether the screen says the local world is being saved (tests).</summary>
    internal bool IsShowingSavingNotice => _exit.IsShowingSavingNotice;

    private void ApplyZoomPreset(int preset)
    {
        // The macro view has its own zoom.
        if (!_options.View.MacroView)
        {
            _cameraRig?.SetZoom(ZoomPreset.ZoomOf(preset));
        }
    }

    private void OnCharacterReceived(char ch)
    {
        if (this.Listens)
        {
            _hudOverlay?.Typing.TypeChar(ch, _session.Death.View is not null);
        }
    }

    private void OnEditingKeyTyped(EditingKeyPress press)
    {
        if (this.Listens)
        {
            _hudOverlay?.Typing.Press(press);
        }
    }

    private Vector2 AutoWalk(float x, float y, float seconds)
    {
        _autoWalked += seconds;
        return _autoWalked <= _options.Automation.AutoWalkSeconds ? new Vector2(x, y) : Vector2.Zero;
    }
}
