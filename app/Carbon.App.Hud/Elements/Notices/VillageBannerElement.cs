// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Status.Villages;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>The banner of a village the hero walks into (ADR-152 D5).</summary>
internal sealed class VillageBannerElement(HudSurface surface, IWorldTerrainView terrain, TimeProvider? clock = null) : ElementView, ITopBanner
{
    private readonly VillageBannerWidget _widget = new();
    private readonly HeroVillage _hero = new();
    private readonly VillageArrival _arrival = new(clock ?? TimeProvider.System);

    // A duel's banner and its ending have the top of the screen: a village entered in it waits until they are gone.
    private bool Waits => surface.State.DuelBoard.IsShown;

    private bool IsHeld => surface.TopStack.IsHeld(TopBanner.Village);

    public TopCard CardOf(BitmapFont font) => this.Waits ? default : _widget.CardOf(font);

    public float GetVisibleBottom()
    {
        _widget.Top = surface.TopStack.Village;
        return this.Waits || this.IsHeld ? 0f : _widget.VisibleBottom;
    }

    internal override void Step(in ElementStep step)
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

        if (terrain.IsReady)
        {
            PointOfInterest? standing = _hero.Look(terrain);
            if (_arrival.TryArrive(terrain.WorldSeed, _hero.Tile.X, _hero.Tile.Y, standing, out PointOfInterest village))
            {
                _widget.Show(terrain.WorldSeed, village);
            }
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (!this.Waits && !this.IsHeld)
        {
            _widget.Top = surface.TopStack.Village;
            _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
        }
    }
}
