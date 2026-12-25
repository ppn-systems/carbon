// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The local player's frame at the head of the left column.</summary>
internal sealed class PlayerFrameElement(HudSurface surface) : HudElementView
{
    private readonly PlayerFrameWidget _widget = new();

    internal override HudElement Element => HudElement.PlayerFrame;

    internal override void Step(in HudStep step) => _widget.Step(step.World, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawSkin(spriteBatch, f.Skin);

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(
            f.Geometry,
            f.World,
            f.Art,
            surface.Settings.EffectiveGraphicsQuality == GraphicsQuality.Low ? 0f : f.AnimTime,
            surface.Settings.ReduceFlashes);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Fonts.Ui, f.World.ActiveCharacterName);
}
