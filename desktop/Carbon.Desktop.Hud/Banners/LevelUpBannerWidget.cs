// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The level-up moment: a banner at the top centre with the new level and, when there are points to spend, how many
/// and the key that opens them. Shown for <see cref="ShowSeconds"/> after the level rises; it fades out at the end.
/// </summary>
internal sealed class LevelUpBannerWidget
{
    /// <summary>Seconds the banner stays.</summary>
    public const float ShowSeconds = 4f;

    private const float FadeSeconds = 0.6f;
    private const float Top = 96f;
    private const float Height = 66f;
    private const float PadX = 28f;
    private const float TitleScale = 1.6f;

    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private float _remaining;
    private ushort _level;
    private bool _held;

    /// <summary>Gets whether the banner shows.</summary>
    public bool IsVisible => _remaining > 0f || _held;

    /// <summary>Shows the banner for <paramref name="level"/>.</summary>
    /// <param name="level">The new level.</param>
    /// <param name="hold">Keep it on screen (screenshot previews).</param>
    public void Show(ushort level, bool hold = false)
    {
        _level = level;
        _remaining = ShowSeconds;
        _held = hold;
    }

    /// <summary>Advances the banner's time.</summary>
    public void Step(float frameDt) => _remaining = MathF.Max(0f, _remaining - MathF.Max(0f, frameDt));

    /// <summary>Gets the title line.</summary>
    public string Title => _title.Format("hud.level_up", new TextArg("level", _level));

    /// <summary>Gets the points line, or an empty string when nothing is left to spend.</summary>
    public string PointsLine(ushort statPoints, ushort skillPoints) =>
        statPoints == 0 && skillPoints == 0
            ? string.Empty
            : _points.Format(
                "hud.level_up_points",
                new TextArg("stats", statPoints),
                new TextArg("skills", skillPoints),
                new TextArg("key", GameText.Get(ControlBindings.Inventory.KeyLabel)));

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(235f);
        RectangleF box = this.Box(font, viewportWidth, statPoints, skillPoints);
        skin.DrawInset(spriteBatch, box, WithAlpha(UiPalette.WindowFill, alpha), WithAlpha(UiPalette.BorderActive, alpha));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(255f);
        RectangleF box = this.Box(font, viewportWidth, statPoints, skillPoints);
        ColorRgba outline = WithAlpha(UiPalette.TextOutline, alpha);
        string points = this.PointsLine(statPoints, skillPoints);
        float titleH = points.Length == 0 ? box.Height : 38f;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.Title, new RectangleF(box.X, box.Y + 2f, box.Width, titleH), WithAlpha(UiPalette.TextWarm, alpha), outline, TitleScale);
        if (points.Length > 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, points, new RectangleF(box.X, box.Y + 38f, box.Width, 22f), WithAlpha(UiPalette.TextPrimary, alpha), outline, 0.95f);
        }
    }

    private static ColorRgba WithAlpha(ColorRgba color, byte alpha) => new(color.R, color.G, color.B, alpha);

    private byte Alpha(float max) => _held ? (byte)max : (byte)(Math.Clamp(_remaining / FadeSeconds, 0f, 1f) * max);

    private RectangleF Box(BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        ArgumentNullException.ThrowIfNull(font);
        float titleW = font.MeasureString(this.Title, TextLayoutOptions.Default, TitleScale).Width;
        float pointsW = font.MeasureString(this.PointsLine(statPoints, skillPoints), TextLayoutOptions.Default, 0.95f).Width;
        float width = MathF.Min(MathF.Max(titleW, pointsW) + (PadX * 2f), viewportWidth - 24f);
        float height = statPoints == 0 && skillPoints == 0 ? 44f : Height;
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), Top, width, height);
    }
}
