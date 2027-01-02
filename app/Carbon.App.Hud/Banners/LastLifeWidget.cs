// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Contracts.Entities.Death;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The death screen of a life that ended (ADR-202): the title high over the body, with the day and the realm it ended in,
/// and under the body a window with the cause and the two things left to do, look on or leave. The window and its buttons
/// stand where <see cref="DeathWindowLayout"/> puts those of any death.
/// </summary>
internal sealed class LastLifeWidget
{
    private const float TitleShare = 0.17f;
    private const float TitleHeight = 56f;
    private const float RuleWidth = 420f;
    private const float TitleScale = 2.2f;

    private static readonly ColorRgba s_edge = new(154, 134, 214, 255);
    private static readonly ColorRgba s_title = new(236, 230, 255, 255);

    private readonly CachedText _day = new();
    private readonly CachedText _killedBy = new();
    private readonly CachedText _lookSub = new();

    /// <summary>Draws the window's plate and its two buttons, and the rule under the title.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight, Vector2? mouse, float opacity, float offsetY)
    {
        ArgumentNullException.ThrowIfNull(skin);
        HudPlate.Draw(spriteBatch, skin, Below(Panel(viewportWidth, viewportHeight), offsetY), edge: s_edge, opacity: opacity);
        RectangleF look = DeathWindowLayout.Respawn(viewportWidth, viewportHeight);
        UiButton.Draw(spriteBatch, skin, Below(look, offsetY), UiButtonKind.Primary, UiButton.Resolve(in look, mouse, pointerDown: false, enabled: true), opacity);
        RectangleF leave = DeathWindowLayout.ReviveHere(viewportWidth, viewportHeight);
        UiButton.Draw(spriteBatch, skin, Below(leave, offsetY), UiButtonKind.Secondary, UiButton.Resolve(in leave, mouse, pointerDown: false, enabled: true), opacity);
    }

    /// <summary>Draws the two thin rules that frame the title, fading towards their ends.</summary>
    public static void DrawGeometry(GeometryBatch batch, int viewportWidth, int viewportHeight, float opacity)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float centre = viewportWidth * 0.5f;
        float top = TitleTop(viewportHeight);
        Rule(batch, centre, top - 10f, opacity);
        Rule(batch, centre, top + TitleHeight + 40f, opacity);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont titleFont,
        in DeathView death,
        string realm,
        int viewportWidth,
        int viewportHeight,
        float titleOpacity,
        float windowOpacity,
        float offsetY)
    {
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(titleOpacity);
        float top = TitleTop(viewportHeight);
        UiText.DrawCenteredText(
            spriteBatch, titleFont, GameText.Get("death.final_title"), new RectangleF(0f, top, viewportWidth, TitleHeight),
            s_title.WithAlphaFactor(titleOpacity), outline, TitleScale);
        UiText.DrawCenteredText(
            spriteBatch, font, this.DescribeDay(death.EndedOnDay, realm), new RectangleF(0f, top + TitleHeight + 6f, viewportWidth, 24f),
            UiPalette.TextWarm.WithAlphaFactor(titleOpacity), outline, UiMetrics.TitleScale);
        if (windowOpacity <= 0f)
        {
            return;
        }

        RectangleF panel = Below(Panel(viewportWidth, viewportHeight), offsetY);
        ColorRgba edge = UiPalette.TextOutline.WithAlphaFactor(windowOpacity);
        RectangleF cause = new(panel.X + DeathWindowLayout.Pad, panel.Y + DeathWindowLayout.Pad, panel.Width - (DeathWindowLayout.Pad * 2f), DeathWindowLayout.CauseHeight);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, this.DescribeCause(in death), in cause, cause.Width, UiPalette.TextPrimary.WithAlphaFactor(windowOpacity), edge, UiMetrics.TitleScale);
        RectangleF note = new(cause.X, cause.Bottom, cause.Width, DeathWindowLayout.LineHeight);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("death.final_note"), in note, note.Width, UiPalette.TextMuted.WithAlphaFactor(windowOpacity), edge, UiMetrics.CaptionScale);
        Label(
            spriteBatch, font, GameText.Get("death.look_on"),
            _lookSub.Format("death.look_on_sub", new TextArg("key", GameText.Get("settings.key.confirm"))),
            Below(DeathWindowLayout.Respawn(viewportWidth, viewportHeight), offsetY), windowOpacity);
        Label(
            spriteBatch, font, GameText.Get("death.leave"), GameText.Get("death.leave_sub"),
            Below(DeathWindowLayout.ReviveHere(viewportWidth, viewportHeight), offsetY), windowOpacity);
    }

    /// <summary>Gets the line of what ended the life; on a later visit, when no cause is told, that it ended.</summary>
    internal string DescribeCause(in DeathView death) => death.Cause switch
    {
        DeathCause.Monster when death.KillerNameKey is { Length: > 0 } key => _killedBy.Format("death.killed_by", new TextArg("name", GameText.Get(key))),
        DeathCause.Starvation => GameText.Get("death.cause.starvation"),
        DeathCause.Drowning => GameText.Get("death.cause.drowning"),
        DeathCause.Explosion => GameText.Get("death.cause.explosion"),
        DeathCause.Lava => GameText.Get("death.cause.lava"),
        DeathCause.Unknown or DeathCause.Monster => GameText.Get("death.final_cause"),
        _ => GameText.Get("death.final_cause"),
    };

    internal string DescribeDay(int day, string realm) =>
        _day.Format("death.final_day", new TextArg("day", day), new TextArg("realm", realm));

    private static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        DeathWindowLayout.Panel(viewportWidth, viewportHeight, notes: 1);

    private static float TitleTop(int viewportHeight) => MathF.Floor(viewportHeight * TitleShare);

    private static RectangleF Below(RectangleF box, float offsetY) => new(box.X, box.Y + offsetY, box.Width, box.Height);

    private static void Rule(GeometryBatch batch, float centre, float y, float opacity)
    {
        ColorRgba ink = s_edge.WithAlphaFactor(opacity);
        ColorRgba clear = ink.WithAlphaFactor(0f);
        float half = RuleWidth * 0.5f;
        batch.FillTriangle(new Vector2(centre - half, y), new Vector2(centre, y - 1f), new Vector2(centre, y + 1f), clear, ink, ink);
        batch.FillTriangle(new Vector2(centre + half, y), new Vector2(centre, y + 1f), new Vector2(centre, y - 1f), clear, ink, ink);
    }

    private static void Label(SpriteBatch spriteBatch, BitmapFont font, string title, string sub, RectangleF button, float opacity)
    {
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        UiText.DrawCenteredText(spriteBatch, font, title, new RectangleF(button.X + 4f, button.Y + 4f, button.Width - 8f, 24f), UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        UiText.DrawCenteredText(spriteBatch, font, sub, new RectangleF(button.X + 4f, button.Y + 26f, button.Width - 8f, 20f), UiPalette.TextMuted.WithAlphaFactor(opacity), outline, UiMetrics.CaptionScale);
    }
}
