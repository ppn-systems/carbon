// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The top-right status effect strip and its details panel (ADR-029).</summary>
internal sealed class StatusEffectsElement(HudSurface surface, StatusEffectStripWidget strip) : HudElementView
{
    internal override HudElement Element => HudElement.StatusEffects;

    internal override void Prepare(in HudStep step)
    {
        // The death screen goes on top (ADR-031): while dead the strip draws nothing and takes no clicks.
        strip.IsSuppressed = (surface.State.DeathPreview ?? step.World.LocalDeath) is not null;
        strip.ShowMinimap = surface.Settings.ShowMinimap;
        strip.Prepare(step.World, step.Fonts!.Ui, step.BackgroundMouse, step.ViewportWidth);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => strip.DrawSkin(spriteBatch, f.Skin, f.World, f.ViewportWidth);

    internal override void DrawGeometry(in HudFrame f) => strip.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => strip.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth);
}
