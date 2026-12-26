// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.ScreenshotTool.Drivers;
using Carbon.ScreenshotTool.Previews;

namespace Carbon.ScreenshotTool;

/// <summary>Implements automated menu/world screenshot capture and driver routing for <c>capture.sh</c>.</summary>
internal sealed class DesktopCaptureSession(DesktopOptions options) : ICaptureSession
{
    private static readonly TimeSpan s_menuDeadline = TimeSpan.FromSeconds(60);

    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly Stopwatch _menuClock = Stopwatch.StartNew();
    private bool _captured;
    private bool _gaveUp;

    public bool SkipSplash => !string.IsNullOrWhiteSpace(_options.CaptureScene);

    public bool TryStartCaptureScene(MenuFlow flow, out Func<GameScene>? nextSceneFactory)
    {
        ArgumentNullException.ThrowIfNull(flow);
        nextSceneFactory = MenuCaptureScenes.Open(flow.Options.CaptureScene, flow);
        return MenuCaptureScenes.Knows(flow.Options.CaptureScene);
    }

    public IMenuSceneCapture CreateMenuCapture(string sceneName) =>
        new MenuCaptureAdapter(new MenuSceneCapture(_options, sceneName), this);

    // A menu scenario that never shows its screen would otherwise wait until capture.sh kills the client.
    private void CheckMenuDeadline(SceneContext context, bool captured)
    {
        _captured |= captured;
        if (_options.CaptureScene.Length == 0 || _captured || _gaveUp)
        {
            return;
        }

        bool known = MenuCaptureScenes.Knows(_options.CaptureScene);
        if (known && _menuClock.Elapsed < s_menuDeadline)
        {
            return;
        }

        _gaveUp = true;
        MissingScene.Report(_options, known ? $"the '{_options.CaptureScene}' screen" : $"unknown CARBON_CAPTURE_SCENE '{_options.CaptureScene}'");
        context.Window.Close();
    }

    public IWorldSceneCapture CreateWorldCapture(IWorldSession session, HudOverlayRenderer hud, DesktopOptions worldOptions) =>
        new WorldCaptureAdapter(new CaptureSetup(session, hud, worldOptions, ToolWords.Read(Environment.GetEnvironmentVariable)));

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

        public WorldCaptureAdapter(CaptureSetup setup)
        {
            _setup = setup;
            _preview = PreviewList.Create(new PreviewSeed(setup.Session, setup.Hud, setup.Words, setup.Options.UiPreview ?? string.Empty, string.Empty));
            _drivers = new CaptureDrivers(DriverList.Create(setup, _preview));
            _capture = new AutoCapture(setup.Options);
        }

        public DesktopInputFrame PinInput(in DesktopInputFrame input) => _preview.PinInput(
            _setup.Options.CaptureMouse is (float x, float y) ? input with { MouseScreenPosition = new Vector2(x, y) } : input);

        public void BeforeUpdate(int frame) => _drivers.Update(frame);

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
            _drivers.Refusal(SceneCheck.Missing(_setup.Options, _setup.Hud.State, _setup.Session, _setup.Hud.Elements.Chat.HasOpenOffer,
                _drivers.ReportsItsWindow));
    }
}
