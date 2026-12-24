// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Targeting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Locked or aimed monster target frame (top centre).</summary>
internal sealed class TargetFrameElement : HudElementView
{
    private readonly MonsterTargetWidget _widget = new();

    internal override HudElement Element => HudElement.TargetFrame;

    internal override void Prepare(in HudStep step) => _widget.UpdateTarget(step.World, step.Feedback, step.AimedWorldPos);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth);

    internal override void DrawGeometry(in HudFrame f) => _widget.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Fonts, f.Art, f.ViewportWidth);
}
