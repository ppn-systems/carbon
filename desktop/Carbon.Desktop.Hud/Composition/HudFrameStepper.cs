// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Desktop.Hud.Activities.Tower;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Hud.Social.GuildWars;
using Carbon.Desktop.Hud.Status.Clock;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>Advances the HUD's model once a frame: clocks, windows, the column, and where the top and left cards start.</summary>
public sealed class HudFrameStepper
{
    private readonly HudSurface _surface;
    private readonly HudElements _elements;
    private readonly ForgeWindow _forge;
    private readonly TownFlight _flight;

    internal HudFrameStepper(HudSurface surface, HudElements elements, ForgeWindow forge, TownFlight flight)
    {
        _surface = surface;
        _elements = elements;
        _forge = forge;
        _flight = flight;
    }

    /// <summary>Gets the seconds the shown HUD has animated.</summary>
    internal float AnimTime { get; private set; }

    /// <summary>
    /// Advances the HUD's per-frame model once, before the frame is drawn. Hidden or not, it stamps the trade clock, binds
    /// the character's marks, watches the flight and ages the notices. The rest (animation clock, forge, element clocks, target
    /// frames, column inset, modal transition, layout) waits for a shown HUD, a ready world and a window that is not empty.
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
        HudUiState state = _surface.State;

        // Stamped also while the HUD is hidden: the ring on the ground and the invitations count by it.
        state.FrameTime = DateTimeOffset.UtcNow;

        if (world.IsReady)
        {
            state.Marks.Bind(_surface.Heroes, world.ActiveCharacterId);
        }

        // A lost link must be seen, so a HUD hidden with F1 comes back with its banner.
        if ((state.LinkPreview ?? world.LinkState) != SessionLinkState.Online)
        {
            state.IsVisible = true;
        }

        _flight.Watch(world, state.IsVisible);
        _elements.Toasts.Age(world, world, world, world.Pets, frameDt);
        if (!state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        HudResourceSet resources = _surface.Resources;
        resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = resources.UiScale.CanvasWidth;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? resources.UiScale.ToCanvas(mouseWindow) : null;

        this.AnimTime += frameDt;
        // What counts down with the world stands with it (ADR-199 D5); the interface itself goes on moving.
        float worldDt = state.IsWorldHeld ? 0f : frameDt;
        state.IsCreativeMode = world.IsLocalPlayerCreative;
        _forge.Step(worldDt, world);
        HudStep step = new(world, worldDt, viewportWidth, BackgroundMouse: null, feedback, aimedWorldPos, Covered: state.Windows.IsCovering);
        HudComposition composition = _elements.Composition;
        HudElementPasses.Step(composition.StepOrder, in step);

        resources.EnsureReady();
        resources.ReloadFontIfLanguageChanged();
        HudElementPasses.Prepare(composition.WorldReadOrder, in step);
        _elements.Invitations.Arrange(frameDt);
        _elements.Column.ApplyInset(
            DayNightClockWidget.ExtraHeight(world.Sky.TimeHour, world.Sky.IsNight, world.Sky.NightEvent, world.Sky.NightEventPhase));

        state.Windows.Transition.ReduceMotion = _surface.Settings.Display.ReduceMotion;
        if (state.Windows.HasOpen)
        {
            state.Chat.Menu.Close(); // a window has the screen, however it opened: no menu stays behind it
        }

        state.Windows.Step(frameDt);
        HudStep layout = step with { BackgroundMouse = state.Windows.HasOpen ? null : mouseScreenPos, Fonts = resources.ActiveHudFontSet };
        HudElementPasses.Prepare(composition.LayoutOrder, in layout);
        this.ArrangeTopStack(world, viewportWidth, frameDt);
        this.ArrangeLeftColumn(world, viewportWidth);
    }

    // The war card is not drawn behind a window, so it holds no place there.
    internal static TopCard WarCardOf(HudUiState state) =>
        !state.IsAlone && state.GuildWar is { } war && !state.Windows.IsCovering
            ? GuildWarWidget.CardOf(war)
            : default;

    // The left column's frames, stacked above the chat box.
    private void ArrangeLeftColumn(IWorldReadModel world, int viewportWidth)
    {
        HudUiState state = _surface.State;
        bool shared = !state.IsAlone;
        _surface.LeftColumn.Arrange(
            ChatPanelLayout.GetPanelRect(viewportWidth, _surface.Resources.UiScale.CanvasHeight).Y,
            shared ? _elements.PlayerTarget.Count : 0,
            shared ? state.Party?.Members.Count ?? 0 : 0,
            PetFrameWidget.IsShown(world.Pets.View));
    }

    // Heights of the cards centred at the top, so none covers another.
    private void ArrangeTopStack(IWorldReadModel world, int viewportWidth, float frameDt)
    {
        TowerView tower = world.Tower.View;
        RiftView rift = world.Rift.View;
        BitmapFont font = _surface.Resources.ActiveHudFontSet.Ui;
        TopCards cards = new(
            War: WarCardOf(_surface.State),
            Connection: _elements.Connection.CardOf(font, viewportWidth),
            ModSync: _elements.ModSync.CardOf(font, viewportWidth),
            Target: _elements.Target.Card,
            Instance: RunCardFold.IsFolded(world) ? default : tower.IsRunning ? TowerRunWidget.CardOf(in tower) : _elements.RiftRun.CardOf(in rift),
            Defence: DefenceBannerWidget.CardOf(world.Defence.View),
            LevelUp: _elements.LevelUp.CardOf(font, viewportWidth),
            WorldEvent: _elements.WorldEvent.CardOf(font, viewportWidth),
            Achievement: _elements.Achievement.CardOf(font, viewportWidth),
            Duel: _elements.DuelBanner.CardOf())
        { Village = _elements.Village.CardOf(font) };
        RectangleF banner = MinimapNavigationBanner.GetRect(viewportWidth, _surface.Settings.Display.ShowMinimap);
        float taken = _elements.PingLine.ShowsNow ? PingLinePlace.Foot : 0f;
        _surface.TopStack.Arrange(in cards, banner.X - (viewportWidth * 0.5f), _surface.Resources.UiScale.CanvasHeight, frameDt, taken);
    }
}
