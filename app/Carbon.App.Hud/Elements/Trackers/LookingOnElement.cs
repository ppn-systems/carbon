// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>Says, at the top of the screen, that the player only looks on (ADR-202) and how to move about and leave.</summary>
internal sealed class LookingOnElement(IWorldCombatView combat) : ElementView
{
    private const float Width = 480f;
    private const float Height = 54f;
    private const float Top = 12f;

    private static readonly ColorRgba s_edge = new(154, 134, 214, 255);

    private readonly CachedText _title = new();
    private readonly CachedText _hint = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f) =>
        HudPlate.Draw(spriteBatch, f.Skin, Box(f.ViewportWidth), edge: s_edge, opacity: 0.92f);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        RectangleF box = Box(f.ViewportWidth);
        RectangleF title = new(box.X + 8f, box.Y + 6f, box.Width - 16f, 22f);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, f.Font, _title.Format("death.looking_on", new TextArg("day", combat.Death.EndedOnDay)), in title, title.Width,
            UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        RectangleF hint = new(box.X + 8f, box.Y + 29f, box.Width - 16f, 18f);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, f.Font,
            _hint.Format(
                "death.looking_on_hint", new TextArg("sprint", GameText.KeyName(GameAction.Sprint))),
            in hint, hint.Width, UiPalette.TextMuted, UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }

    private static RectangleF Box(int viewportWidth) => new(MathF.Floor((viewportWidth - Width) * 0.5f), Top, Width, Height);
}
