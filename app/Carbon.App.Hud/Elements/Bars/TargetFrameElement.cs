// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>Locked or aimed monster target frame (top centre).</summary>
internal sealed class TargetFrameElement(HudSurface surface, ICharacterProfile profile, IWorldCombatView combat, IWorldTerrainView terrain) : ElementView
{
    private readonly MonsterTargetWidget _widget = new();

    public TopCard Card => _widget.Card;

    internal override void Prepare(in ElementStep step) =>
        _widget.UpdateTarget(profile, combat, terrain, step.Feedback, step.AimedWorldPos, step.FrameDt,
            surface.Settings.Display.ReduceMotion, surface.Settings.Display.ReduceFlashes, surface.Art);

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        _widget.Top = surface.TopStack.Target;
        _widget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth);
    }

    internal override void DrawGeometry(in ElementFrame f) => _widget.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawText(spriteBatch, f.Fonts, f.Art, f.ViewportWidth);
}
