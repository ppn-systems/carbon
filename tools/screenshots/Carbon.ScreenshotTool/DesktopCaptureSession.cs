// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Settings.Diagnostics;
using Carbon.App.Rendering.Feedback;
using Carbon.App.CaptureHooks;
using Carbon.App.Input;
using Carbon.App.Menu;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.ScreenshotTool.Drivers;
using Carbon.ScreenshotTool.Previews;

namespace Carbon.ScreenshotTool;

/// <summary>Implements automated menu/world screenshot capture and driver routing for <c>capture.sh</c>.</summary>
internal sealed class DesktopCaptureSession(PathOptions paths, AutomationOptions automation, ToolWords words) : ICaptureSession
{
    private static readonly TimeSpan s_menuDeadline = TimeSpan.FromSeconds(60);

    private readonly PathOptions _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly AutomationOptions _automation = automation ?? throw new ArgumentNullException(nameof(automation));
    private readonly ToolWords _words = words ?? throw new ArgumentNullException(nameof(words));
    private readonly Stopwatch _menuClock = Stopwatch.StartNew();
    private bool _captured;
    private bool _gaveUp;
    private IWorldSession? _session;

    /// <summary>Takes the session of the run, which the world capture is composed from.</summary>
    public void Attach(IWorldSession session) => _session = session ?? throw new ArgumentNullException(nameof(session));

    public bool SkipSplash => !string.IsNullOrWhiteSpace(_words.CaptureScene);

    public bool TryStartCaptureScene(MenuFlow flow, out Func<GameScene>? nextSceneFactory)
    {
        ArgumentNullException.ThrowIfNull(flow);
        nextSceneFactory = MenuCaptureScenes.Open(_words.CaptureScene, flow);
        return MenuCaptureScenes.Knows(_words.CaptureScene);
    }

    public DebugFacts? PinnedDebugFacts => _words.Debug ? CaptureDebugSample.Facts(_words.Ping) : null;

    public IMenuSceneCapture CreateMenuCapture(string sceneName) =>
        new MenuCaptureAdapter(new MenuSceneCapture(_words, _automation.AutoExit, sceneName), this);

    // A menu scenario that never shows its screen would otherwise wait until capture.sh kills the client.
    private void CheckMenuDeadline(SceneContext context, bool captured)
    {
        _captured |= captured;
        if (_words.CaptureScene.Length == 0 || _captured || _gaveUp)
        {
            return;
        }

        bool known = MenuCaptureScenes.Knows(_words.CaptureScene);
        if (known && _menuClock.Elapsed < s_menuDeadline)
        {
            return;
        }

        _gaveUp = true;
        MissingScene.Report(_words, known ? $"the '{_words.CaptureScene}' screen" : $"unknown CARBON_CAPTURE_SCENE '{_words.CaptureScene}'");
        context.Window.Close();
    }

    public IWorldSceneCapture CreateWorldCapture(HudOverlay hud)
    {
        ArgumentNullException.ThrowIfNull(hud);
        // The picture shows the scenario's ping, not the machine's.
        hud.Surface.PinnedPing = _words.Ping;
        return new WorldCaptureAdapter(new CaptureSetup(_session ?? throw new InvalidOperationException("No session was attached to the capture."), hud, _automation, _paths, _words));
    }

    private sealed class MenuCaptureAdapter(MenuSceneCapture inner, DesktopCaptureSession owner) : IMenuSceneCapture
    {
        public bool IsEnabled => inner.IsEnabled;

        public void AfterRender(SceneContext context, bool ready)
        {
            inner.AfterRender(context, ready);
            owner.CheckMenuDeadline(context, inner.IsCaptured);
        }
    }

    private sealed class WorldCaptureAdapter : IWorldSceneCapture
    {
        private readonly CaptureSetup _setup;
        private readonly UiPreview _preview;
        private readonly CaptureDrivers _drivers;
        private readonly AutoCapture _capture;
        private Func<string?>? _missing;
        private readonly DreadPin? _dread;
        private int _frame;

        public WorldCaptureAdapter(CaptureSetup setup)
        {
            _setup = setup;
            _preview = PreviewList.Create(new PreviewSeed(setup.Session, setup.Hud, setup.Words, setup.Automation.UiPreview ?? string.Empty, string.Empty));
            _drivers = new CaptureDrivers(DriverList.Create(setup, _preview));
            _capture = new AutoCapture(setup.Automation, setup.Words);
            _dread = DreadPin.Read(setup.Words.Dread);
        }

        public DesktopInputFrame PinInput(in DesktopInputFrame input) => _drivers.PinInput(
            _setup.Words.CaptureMouse is (float x, float y) ? input with { MouseScreenPosition = new Vector2(x, y) } : input);

        public void BeforeUpdate(int frame)
        {
            _frame = frame;
            _drivers.Update(frame);
        }

        public DreadView PinDread(DreadView seen, Vector2 hero, float tileSize) =>
            _dread is { } pin ? pin.Over(in seen, hero, tileSize, _capture.FramesSince(_frame)) : seen;

        public Vector2? ApplyFrameAids(int windowWidth, int windowHeight, CombatFeedbackTracker feedback, int frame)
        {
            Vector2? pointer = _preview.Apply(new PreviewFrame(windowWidth, windowHeight, feedback));
            return _drivers.Mouse(frame, windowWidth, windowHeight) ?? pointer;
        }

        public Vector2 SteerMovement(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 playerPos) =>
            _drivers.Steer(move, remotes, playerPos);

        public void AfterFrame(
            SceneContext context,
            int frame,
            bool otherInteractionsWaiting,
            IReadOnlyList<RemoteEntityView> remotes,
            WaterView water,
            Func<Vector2, Vector2> worldToScreen,
            bool playerDead)
        {
            // The window is asked for its size only when the drivers are asked to wait.
            Vector2 window = otherInteractionsWaiting ? default : new Vector2(context.WindowWidth, context.WindowHeight);
            CaptureFrame view = new(frame, remotes, water, worldToScreen, window, playerDead, _setup.Session.Rift.View.IsSelfDown);
            _drivers.AfterRender(view);
            _capture.AfterFrame(context, frame, otherInteractionsWaiting || _drivers.IsCaptureWaiting(view), _missing ??= this.Missing);
        }

        // The scene check speaks before the drivers do: it knows the window that was asked for.
        private string? Missing() =>
            _drivers.Refusal(SceneCheck.Missing(_setup.Words, _setup.Automation, _setup.Hud.State, _setup.Session, _setup.Hud.Elements.Chat.HasOpenOffer,
                _drivers.ReportsItsWindow));
    }
}
