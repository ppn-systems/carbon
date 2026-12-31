// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Status.Villages;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>The banner of a village the hero walks into (ADR-152 D5).</summary>
internal sealed class VillageBannerElement(HudSurface surface, TimeProvider? clock = null) : HudElementView, ITopBanner
{
    private readonly VillageBannerWidget _widget = new();
    private readonly HeroVillage _hero = new();
    private readonly VillageArrival _arrival = new(clock ?? TimeProvider.System);

    // A duel's banner and its ending have the top of the screen: a village entered in it waits until they are gone.
    private bool Waits => surface.State.DuelBoard.IsShown;

    private bool IsHeld => surface.TopStack.IsHeld(TopBanner.Village);

    public TopCard CardOf(BitmapFont font) => this.Waits ? default : _widget.CardOf(font);

    public float GetVisibleBottom(IWorldReadModel world)
    {
        _widget.Top = surface.TopStack.Village;
        return this.Waits || this.IsHeld ? 0f : _widget.VisibleBottom;
    }

    internal override void Step(in HudStep step)
    {
        if (!this.Waits)
        {
            _widget.ReduceMotion = surface.Settings.Display.ReduceMotion;
            _widget.Step(step.FrameDt, step.Covered || this.IsHeld);
            if (surface.TopStack.IsEvicted(TopBanner.Village))
            {
                _widget.Dismiss();
            }
        }

        if (step.World.IsReady)
        {
            PointOfInterest? standing = _hero.Look(step.World);
            if (_arrival.TryArrive(step.World.WorldSeed, _hero.Tile.X, _hero.Tile.Y, standing, out PointOfInterest village))
            {
                _widget.Show(step.World.WorldSeed, village);
            }
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.Waits && !this.IsHeld)
        {
            _widget.Top = surface.TopStack.Village;
            _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
        }
    }
}
