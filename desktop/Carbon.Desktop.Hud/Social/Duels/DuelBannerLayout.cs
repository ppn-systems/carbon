// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>Every rectangle of the duel's banner at the top centre. The own side is left.</summary>
internal static class DuelBannerLayout
{
    public const float Width = 520f;
    public const float Height = 52f;

    /// <summary>How much lower the banner's foot reaches while the ending's word shows under it.</summary>
    public const float EndingHeight = 78f;

    private const float PlateWidth = 300f;
    private const float SideInset = 40f;
    private const float ClockWidth = 72f;
    private const float ButtonSize = 24f;
    private const float BarTop = 28f;
    private const float BarHeight = 14f;

    /// <summary>Whether <paramref name="point"/> is on the banner as far as a press goes: only while the fight can be given up.</summary>
    public static bool Covers(DuelBoard board, int viewportWidth, float top, Vector2 point) =>
        board.CanGiveUp && Banner(viewportWidth, top).Contains(point);

    public static RectangleF Banner(int viewportWidth, float top)
    {
        float width = MathF.Min(Width, viewportWidth - (2f * UiMetrics.Space4));
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), top, width, Height);
    }

    /// <summary>The plate under the banner that the ending's word and the other's name stand on.</summary>
    public static RectangleF EndingPlate(in RectangleF banner) =>
        new(MathF.Floor(banner.X + ((banner.Width - PlateWidth) * 0.5f)), banner.Bottom + 4f, PlateWidth, EndingHeight - 4f);

    /// <summary>The plate of the way back to the ring, with its line and number.</summary>
    public static RectangleF ReturnPlate(int viewportWidth, int viewportHeight) =>
        new(MathF.Floor((viewportWidth - PlateWidth) * 0.5f), MathF.Floor(viewportHeight * 0.18f) - 18f, PlateWidth, 92f);

    public static RectangleF GiveUp(in RectangleF banner) =>
        new(banner.X + UiMetrics.Space2, banner.Y + ((banner.Height - ButtonSize) * 0.5f), ButtonSize, ButtonSize);

    public static RectangleF Clock(in RectangleF banner) =>
        new(MathF.Floor(banner.X + ((banner.Width - ClockWidth) * 0.5f)), banner.Y + 14f, ClockWidth, 24f);

    public static RectangleF Bar(in RectangleF banner, bool own)
    {
        float width = MathF.Floor((banner.Width - ClockWidth) * 0.5f) - SideInset;
        float x = own ? banner.X + SideInset : banner.Right - SideInset - width;
        return new RectangleF(x, banner.Y + BarTop, width, BarHeight);
    }

    public static RectangleF Name(in RectangleF banner, bool own)
    {
        RectangleF bar = Bar(in banner, own);
        return new RectangleF(bar.X, banner.Y + 8f, bar.Width, 16f);
    }
}
