// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Status.Sleep;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The screen while a night is slept (ADR-200 D7): over the HUD and every window.</summary>
internal sealed class NightVeilElement(HudSurface surface, IWorldCombatView combat) : ElementView
{
    private readonly NightFade _fade = new();

    internal override bool IsShown => _fade.Darkness > 0f;

    internal override void Step(in ElementStep step)
    {
        NightSleepView night = combat.Pose.Sleep.Night;
        _fade.Step(in night, step.FrameDt, surface.Settings.Display.ReduceMotion);
    }

    internal override void DrawGeometry(in ElementFrame f) =>
        NightVeil.Draw(f.Geometry, f.ViewportWidth, f.ViewportHeight, _fade.Darkness, _fade.IsMorning);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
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
