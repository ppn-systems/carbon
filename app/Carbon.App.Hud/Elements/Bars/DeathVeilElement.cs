// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Hud.Banners;
using Carbon.App.Ui.Skin;
using Carbon.Maps.Generators;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>Veil over the world while the player is down (ADR-031), clear around the body.</summary>
internal sealed class DeathVeilElement(HudSurface surface) : ElementView
{
    internal override void DrawGeometry(in ElementFrame f)
    {
        // The camera follows the hero, so the middle of the screen is the body unless the scene says otherwise.
        Vector2 body = f.PlayerCanvasPos ?? new Vector2(f.ViewportWidth * 0.5f, f.ViewportHeight * 0.5f);
        float tile = WorldGenerationConfig.DefaultTileSize * f.CameraZoom / surface.Resources.UiScale.Scale;
        DeathVeil.Draw(f.Geometry, f.ViewportWidth, f.ViewportHeight, body, tile, surface.Death.VeilOpacity, f.Death is { IsFinal: true },
            f.Skin?.Mood ?? UnderworldMood.Neutral, (surface.Death.Age - DeathMotion.FallSeconds - DeathMotion.RiseSeconds) / DeathVeil.LightOutSeconds);
    }
}
