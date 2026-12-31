// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Status.Sleep;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The screen while a night is slept (ADR-200 D7): over the HUD and every window.</summary>
internal sealed class NightVeilElement(HudSurface surface, IWorldCombatView combat) : HudElementView
{
    private readonly NightFade _fade = new();

    internal override bool IsShown => _fade.Darkness > 0f;

    internal override void Step(in HudStep step)
    {
        NightSleepView night = combat.Pose.Sleep.Night;
        _fade.Step(in night, step.FrameDt, surface.Settings.Display.ReduceMotion);
    }

    internal override void DrawGeometry(in HudFrame f) =>
        NightVeil.Draw(f.Geometry, f.ViewportWidth, f.ViewportHeight, _fade.Darkness, _fade.IsMorning);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        float darkness = _fade.Darkness;
        if (darkness < 0.5f || _fade.IsMorning)
        {
            return;
        }

        Vector2 moon = NightVeil.Moon(f.ViewportWidth, f.ViewportHeight);
        RectangleF line = new(0f, moon.Y + 48f, f.ViewportWidth, 24f);
        UiText.DrawCenteredText(
            spriteBatch, f.Fonts.Ui, GameText.Get("sleep.passing"), in line,
            UiPalette.TextPrimary.WithAlphaFactor((darkness * 2f) - 1f), UiPalette.TextOutline.WithAlphaFactor((darkness * 2f) - 1f));
    }
}
