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
using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;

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
        new WorldCaptureAdapter(session, hud, worldOptions);

    private sealed class MenuCaptureAdapter(MenuSceneCapture inner, DesktopCaptureSession owner) : IMenuSceneCapture
    {
        public bool IsEnabled => inner.IsEnabled;

        public void AfterRender(SceneContext context, bool ready)
        {
            inner.AfterRender(context, ready);
            owner.CheckMenuDeadline(context, inner.IsCaptured);
        }
    }

    private sealed class WorldCaptureAdapter(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options) : IWorldSceneCapture
    {
        private const int ModalOpenFrame = 15;
        private const int ModalSettleFrames = 45;

        private readonly ScreenshotAids _aids = new(options);
        private readonly AutoCapture _capture = new(options);
        private readonly CaptureSubject _subject = new(options.CaptureSubject);
        private readonly EnchantCaptureDriver _enchant = new(session, hud, options);
        private readonly EquipArmorDriver _equip = new(session);
        private readonly CommerceCaptureDriver _commerce = new(session, hud, options.CaptureModal);
        private readonly NoticeCaptureDriver _notices = new(session);
        private readonly ArrivalCaptureDriver _arrivals = new(session);
        private readonly TravelCaptureDriver _travel = new(session, Environment.GetEnvironmentVariable("CARBON_CAPTURE_TRAVEL"), Environment.GetEnvironmentVariable("CARBON_CAPTURE_FLIGHT_FRAME"));
        private readonly bool _reduceMotion = Environment.GetEnvironmentVariable("CARBON_CAPTURE_REDUCE_MOTION") == "1";
        private readonly SampleStatePreview _sample = new(session, options.UiPreview);
        private readonly MomentCaptureDriver _moment = new(session, options.UiPreview, Environment.GetEnvironmentVariable("CARBON_PREVIEW_AGE"));
        private readonly SkillCastCaptureDriver _cast = new(session, Environment.GetEnvironmentVariable("CARBON_CAPTURE_CAST"));
        private readonly ActCaptureDriver _act = new(session, Environment.GetEnvironmentVariable("CARBON_CAPTURE_ACT"));
        private Func<string?>? _missing;
        private readonly VoyageCaptureDriver _voyage = new(session, Environment.GetEnvironmentVariable("CARBON_CAPTURE_VOYAGE"));
        private readonly FishingCaptureDriver _fishing = new(session, Environment.GetEnvironmentVariable("CARBON_CAPTURE_FISHING"));

        public DesktopInputFrame PinInput(in DesktopInputFrame input) => _aids.PinMouse(input, hud);

        public void BeforeUpdate(int frame)
        {
            hud.Settings.Display.ReduceMotion |= _reduceMotion;
            _enchant.Update(frame);
            _equip.Update(frame);
            _notices.Update(frame);
            if (!_equip.IsCaptureWaiting(frame))
            {
                _travel.Update(frame);
            }

            _sample.Update(frame);
            _cast.Update(frame);
            _moment.Update(hud, frame);
            _act.Update(frame);
            _arrivals.Update(frame);
            _voyage.Update(frame);
            _fishing.Update(frame);
        }

        public Vector2? ApplyFrameAids(int windowWidth, int windowHeight, CombatFeedbackTracker feedback, int frame)
        {
            Vector2? pos = _aids.Apply(hud, session, windowWidth, windowHeight, feedback);
            return _enchant.TooltipMouse(frame, windowWidth, windowHeight) ?? pos;
        }

        public Vector2 SteerMovement(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 playerPos) =>
            _fishing.Steer(_voyage.Steer(_subject.Steer(move, remotes, playerPos)));

        // The keeper arrives a moment after the world does: open the shop once, when the keeper is in view.
        private bool OpenFestivalShop(IReadOnlyList<RemoteEntityView> remotes)
        {
            for (int i = 0; i < remotes.Count && !hud.FestivalWindow.IsOpen; i++)
            {
                if (remotes[i].Kind == EntityKind.Npc && remotes[i].ArchetypeId == WorldActorCatalog.FestivalKeeper)
                {
                    hud.FestivalWindow.Open(remotes[i].NetworkId);
                }
            }

            return hud.FestivalWindow.IsOpen;
        }

        public void AfterFrame(
            SceneContext context,
            int frame,
            bool otherInteractionsWaiting,
            IReadOnlyList<RemoteEntityView> remotes,
            WaterView water,
            Func<Vector2, Vector2> worldToScreen,
            bool playerDead)
        {
            bool shopWaiting = options.CaptureModal == "festival" && !this.OpenFestivalShop(remotes);
            _commerce.Update(frame, remotes);
            // A window rises into place over ModalTransition's open time; the capture waits until it has settled.
            bool windowArriving = options.CaptureModal.Length > 0 && frame < ModalOpenFrame + ModalSettleFrames;
            if (frame == ModalOpenFrame && options.CaptureModal.Length > 0 && options.CaptureModal != "festival" && !CommerceCaptureDriver.Opens(options.CaptureModal))
            {
                CaptureModalOpener.Open(hud, session, options.CaptureModal);
            }

            _capture.AfterFrame(
                context,
                frame,
                otherInteractionsWaiting ||
                shopWaiting ||
                windowArriving ||
                _enchant.IsCaptureWaiting(frame) ||
                _equip.IsCaptureWaiting(frame) ||
                _commerce.IsCaptureWaiting(frame) ||
                _notices.IsCaptureWaiting(frame) ||
                _travel.IsCaptureWaiting(frame) ||
                _cast.IsCaptureWaiting(frame) ||
                _moment.IsCaptureWaiting(frame) ||
                _act.IsCaptureWaiting(frame) ||
                _arrivals.IsCaptureWaiting ||
                _voyage.IsCaptureWaiting(frame) ||
                _fishing.IsCaptureWaiting(frame) ||
                _sample.IsCaptureWaiting(frame) ||
                _subject.IsCaptureWaiting(frame, remotes, water, worldToScreen, context.WindowWidth, context.WindowHeight, playerDead, session.Rift.View.IsSelfDown),
                _missing ??= this.Missing);
        }

        private string? Missing() =>
            SceneCheck.Missing(options, hud.State, session, hud.Elements.Chat.HasOpenOffer) ??
            _subject.Failure ?? _commerce.Failure ?? _enchant.Failure ?? _equip.Failure ?? _notices.Failure ?? _travel.Failure ?? _sample.Failure ?? _cast.Failure ?? _moment.Failure ?? _act.Failure ?? _voyage.Failure ?? _fishing.Failure;
    }
}
