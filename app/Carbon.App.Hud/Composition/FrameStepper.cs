// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Activities.Pets;
using Carbon.App.Hud.Activities.Tower;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Hud.Elements.Trackers;
using Carbon.App.Hud.Minimap;
using Carbon.App.Hud.Reveal;
using Carbon.App.Hud.Settings.Diagnostics;
using Carbon.App.Hud.Social.GuildWars;
using Carbon.App.Hud.Status.Clock;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Composition;

/// <summary>Advances the HUD's model once a frame: clocks, windows, the column, and where the top and left cards start.</summary>
public sealed class FrameStepper
{
    private readonly HudSurface _surface;
    private readonly ElementCatalog _elements;
    private readonly ForgeWindow _forge;
    private readonly TownFlight _flight;
    private readonly DeepClimb _climb;
    private readonly HudReveal _reveal;
    private readonly BagOpeningWatch _openings;

    internal FrameStepper(
        HudSurface surface, ElementCatalog elements, ForgeWindow forge, TownFlight flight, DeepClimb climb, HudReveal reveal,
        BagOpeningWatch openings)
    {
        this.Underworld = elements.Underworld;
        _reveal = reveal;
        _openings = openings;
        _surface = surface;
        _elements = elements;
        _forge = forge;
        _flight = flight;
        _climb = climb;
    }

    /// <summary>Gets what makes the underworld's mood of this frame.</summary>
    internal UnderworldSense Underworld { get; }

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
        HudState state = _surface.State;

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
        _climb.Watch(world, state.IsVisible);
        _elements.Toasts.Age(frameDt);
        this.Underworld.Step(world, state.DreadPreview ?? state.Dread, frameDt, _surface.Settings.Display);
        // Nothing of the underworld plays behind the film of a climb, where it would run out unseen.
        this.Underworld.IsFilmed = _climb.IsRunning;
        this.StepReveal(world, frameDt);
        if (!state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        HudResources resources = _surface.Resources;
        resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = resources.UiScale.CanvasWidth;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? resources.UiScale.ToCanvas(mouseWindow) : null;

        this.AnimTime += frameDt;
        // What counts down with the world stands with it (ADR-199 D5); the interface itself goes on moving.
        float worldDt = state.IsWorldHeld ? 0f : frameDt;
        state.IsCreativeMode = world.IsLocalPlayerCreative;
        _forge.Step(worldDt);
        ElementStep step = new(worldDt, viewportWidth, BackgroundMouse: null, feedback, aimedWorldPos, Covered: state.Windows.IsCovering);
        ElementOrder composition = _elements.Composition;
        ElementPasses.Step(composition.StepOrder, in step);

        resources.EnsureReady();
        resources.ReloadFontIfLanguageChanged();
        ElementPasses.Prepare(composition.WorldReadOrder, in step);
        _elements.Invitations.Arrange(frameDt);
        _elements.Column.ApplyInset(
            DayNightClockWidget.ExtraHeight(world.Sky.TimeHour, world.Sky.IsNight, world.Sky.NightEvent, world.Sky.NightEventPhase));

        state.Windows.Transition.ReduceMotion = _surface.Settings.Display.ReduceMotion;
        if (state.Windows.HasOpen)
        {
            state.Chat.Menu.Close(); // a window has the screen, however it opened: no menu stays behind it
        }

        state.Windows.Step(frameDt);
        ElementStep layout = step with { BackgroundMouse = state.Windows.HasOpen ? null : mouseScreenPos, Fonts = resources.ActiveHudFontSet };
        ElementPasses.Prepare(composition.LayoutOrder, in layout);
        this.ArrangeTopStack(world, viewportWidth, frameDt);
        this.ArrangeLeftColumn(world, viewportWidth);
    }

    // A reveal only pictures what is done: a hidden screen, a death and a lost link take it down.
    private void StepReveal(IWorldReadModel world, float frameDt)
    {
        HudState state = _surface.State;
        _openings.Step();
        // Behind the film of a climb a reveal would run out unseen.
        _reveal.IsHeld = _climb.IsRunning;
        if (!_reveal.IsOpen)
        {
            return;
        }

        if (!state.IsVisible || !world.IsReady || world.Death.View is not null || state.DeathPreview is not null
            || (state.LinkPreview ?? world.LinkState) != SessionLinkState.Online)
        {
            _reveal.Clear();
            return;
        }

        if (!_reveal.IsHeld)
        {
            _reveal.Show.Step(frameDt, world.LocalPlayerInterpolatedPosition);
        }
    }

    // The war card is not drawn behind a window, so it holds no place there.
    internal static TopCard WarCardOf(HudState state) =>
        !state.IsAlone && state.GuildWar is { } war && !state.Windows.IsCovering
            ? GuildWarWidget.CardOf(war)
            : default;

    // The left column's frames, stacked above the chat box.
    private void ArrangeLeftColumn(IWorldReadModel world, int viewportWidth)
    {
        HudState state = _surface.State;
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
        {
            Village = _elements.Village.CardOf(font),
            Deep = _elements.DeepArrival.CardOf(font),
            DeepUnder = this.HeroPlateTop(),
        };
        RectangleF banner = MinimapNavigationBanner.GetRect(viewportWidth, _surface.Settings.Display.ShowMinimap);
        float taken = _elements.PingLine.ShowsNow ? PingLinePlace.Foot : 0f;
        _surface.TopStack.Arrange(in cards, banner.X - (viewportWidth * 0.5f), _surface.Resources.UiScale.CanvasHeight, frameDt, taken);
    }

    // On the canvas; 0 without a plate.
    private float HeroPlateTop()
    {
        RectangleF plate = _surface.State.HeroPlate;
        return plate.Height > 0f ? _surface.Resources.UiScale.ToCanvas(new Vector2(plate.X, plate.Y)).Y : 0f;
    }
}
