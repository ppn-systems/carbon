// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The local player's frame at the head of the left column.</summary>
internal sealed class PlayerFrameElement(HudSurface surface, ICharacterProfile profile, IWorldCombatView combat) : ElementView
{
    private readonly PlayerFrameWidget _widget = new();

    internal override void Step(in ElementStep step) => _widget.Step(combat, step.FrameDt);

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawSkin(spriteBatch, f.Skin);

    internal override void DrawGeometry(in ElementFrame f) =>
        _widget.DrawGeometry(
            f.Geometry,
            profile,
            f.Art,
            surface.QualityInUse == GraphicsQuality.Low ? 0f : f.AnimTime,
            surface.Settings.Display.ReduceFlashes,
            f.Skin.Mood);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) =>
        _widget.DrawText(spriteBatch, f.Skin, f.Fonts.Ui, profile.ActiveCharacterName, f.BackgroundMouse, f.ViewportWidth, f.ViewportHeight);
}
