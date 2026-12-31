// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>Locked or aimed monster target frame (top centre).</summary>
internal sealed class TargetFrameElement(HudSurface surface, ICharacterProfile profile, IWorldCombatView combat, IWorldTerrainView terrain) : HudElementView
{
    private readonly MonsterTargetWidget _widget = new();

    public TopCard Card => _widget.Card;

    internal override void Prepare(in HudStep step) =>
        _widget.UpdateTarget(profile, combat, terrain, step.Feedback, step.AimedWorldPos, step.FrameDt,
            surface.Settings.Display.ReduceMotion, surface.Settings.Display.ReduceFlashes, surface.Art);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        _widget.Top = surface.TopStack.Target;
        _widget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth);
    }

    internal override void DrawGeometry(in HudFrame f) => _widget.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Fonts, f.Art, f.ViewportWidth);
}
