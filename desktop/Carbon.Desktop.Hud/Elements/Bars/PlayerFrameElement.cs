// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Status;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The local player's frame at the head of the left column.</summary>
internal sealed class PlayerFrameElement(HudSurface surface, ICharacterProfile profile, IWorldCombatView combat) : HudElementView
{
    private readonly PlayerFrameWidget _widget = new();

    internal override void Step(in HudStep step) => _widget.Step(combat, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawSkin(spriteBatch, f.Skin);

    internal override void DrawGeometry(in HudFrame f) =>
        _widget.DrawGeometry(
            f.Geometry,
            profile,
            f.Art,
            surface.QualityInUse == GraphicsQuality.Low ? 0f : f.AnimTime,
            surface.Settings.Display.ReduceFlashes);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        _widget.DrawText(spriteBatch, f.Skin, f.Fonts.Ui, profile.ActiveCharacterName, f.BackgroundMouse, f.ViewportWidth, f.ViewportHeight);
}
