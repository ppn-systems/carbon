// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Scenes;
using Carbon.Progression.Actors;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.ScreenshotTool;

/// <summary>Implements automated menu/world screenshot capture and driver routing for <c>capture.sh</c>.</summary>
internal sealed class DesktopCaptureSession(DesktopOptions options) : ICaptureSession
{
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    public bool SkipSplash => !string.IsNullOrWhiteSpace(_options.CaptureScene);

    public bool TryStartCaptureScene(MenuFlow flow, out Func<GameScene>? nextSceneFactory, out Task<AuthenticationOutcome>? pendingSignIn)
    {
        nextSceneFactory = null;
        pendingSignIn = null;
        GameServer server = flow.SelectedServer;
        switch (flow.Options.CaptureScene)
        {
            case "singleplayer":
                nextSceneFactory = () => new SingleplayerWorldScene(flow);
                return true;
            case "language":
                nextSceneFactory = () => new LanguageScene(flow);
                return true;
            case "options":
                nextSceneFactory = () => new MenuSettingsScene(flow);
                return true;
            case "profile":
                nextSceneFactory = () => new ProfileScene(flow);
                return true;
            case "server_join":
                nextSceneFactory = () => new ServerJoinScene(flow);
                return true;
            case "server":
                nextSceneFactory = () => new ServerSelectScene(flow);
                return true;
            case "characters":
                pendingSignIn = flow.Session.RegisterAsync(server.Host, server.Port, flow.Options.Username, flow.Options.Password);
                return true;
            case RosterCapture.SceneName:
                pendingSignIn = RosterCapture.RegisterWithHeroesAsync(flow.Session, server, flow.Options);
                return true;
            default:
                return false;
        }
    }

    public IMenuSceneCapture CreateMenuCapture(string sceneName)
    {
        string target = string.Equals(sceneName, "characters", StringComparison.Ordinal) &&
                        string.Equals(_options.CaptureScene, RosterCapture.SceneName, StringComparison.Ordinal)
            ? RosterCapture.SceneName
            : sceneName;
        return new MenuCaptureAdapter(new MenuSceneCapture(_options, target));
    }

    public IWorldSceneCapture CreateWorldCapture(IWorldSession session, HudOverlayRenderer hud, DesktopOptions worldOptions) =>
        new WorldCaptureAdapter(session, hud, worldOptions);

    private sealed class MenuCaptureAdapter(MenuSceneCapture inner) : IMenuSceneCapture
    {
        public bool IsEnabled => inner.IsEnabled;

        public void AfterRender(SceneContext context, bool ready) => inner.AfterRender(context, ready);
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
        private readonly SkillCastCaptureDriver _cast = new(session);

        public DesktopInputFrame PinInput(in DesktopInputFrame input) => _aids.PinMouse(input);

        public void BeforeUpdate(int frame)
        {
            _enchant.Update(frame);
            _equip.Update(frame);
            _notices.Update(frame);
            _cast.Update(frame);
        }

        public Vector2? ApplyFrameAids(int windowWidth, int windowHeight, CombatFeedbackTracker feedback, int frame)
        {
            Vector2? pos = _aids.Apply(hud, session, windowWidth, windowHeight, feedback);
            return _enchant.TooltipMouse(frame, windowWidth, windowHeight) ?? pos;
        }

        public Vector2 SteerMovement(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 playerPos) =>
            _subject.Steer(move, remotes, playerPos);

        // The keeper arrives a moment after the world does: open the shop once, when the keeper is in view.
        private bool OpenFestivalShop(IReadOnlyList<RemoteEntityView> remotes)
        {
            for (int i = 0; i < remotes.Count && !hud.State.ShowFestivalModal; i++)
            {
                if (remotes[i].Kind == EntityKind.Npc && remotes[i].ArchetypeId == WorldActorCatalog.FestivalKeeper)
                {
                    hud.State.OpenFestival(remotes[i].NetworkId);
                }
            }

            return hud.State.ShowFestivalModal;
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
                _cast.IsCaptureWaiting(frame) ||
                _subject.IsCaptureWaiting(frame, remotes, water, worldToScreen, context.WindowWidth, context.WindowHeight, playerDead, session.Rift.IsSelfDown, session.LocalPlayerHealth < session.LocalPlayerMaxHealth * 0.3f));
        }
    }
}
