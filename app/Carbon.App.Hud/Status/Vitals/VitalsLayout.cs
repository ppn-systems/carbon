// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Common.Frames;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Status.Vitals;

/// <summary>
/// Rectangles of the vitals cluster, one computation shared by every pass. Health and mana stand over the stamina bar, the
/// food and rest tiles close the same rectangle on the right, and the caption pill and cosiness badge hang above them:
/// <code>
/// [ HP ......... ] [ MP ......... ] [food] [rest]
/// [ stamina ...................... ]
/// </code>
/// </summary>
internal readonly struct VitalsLayout
{
    /// <summary>Width of the health and of the mana bar.</summary>
    internal const float BarWidth = BottomBarLayout.VitalsBarWidth;

    /// <summary>Height of the health and mana bars.</summary>
    internal const float BarHeight = 18f;

    /// <summary>Height of the stamina bar and the space over it.</summary>
    internal const float ThinBarHeight = 6f;

    internal const float ThinBarGap = 3f;

    /// <summary>Width of a food or rest tile.</summary>
    internal const float TileWidth = BottomBarLayout.VitalsTileWidth;

    /// <summary>Height of a tile and of the whole cluster.</summary>
    internal const float ClusterHeight = BarHeight + ThinBarGap + ThinBarHeight;

    /// <summary>Space between the columns.</summary>
    internal const float Gap = BottomBarLayout.VitalsGap;

    /// <summary>Width of the cluster.</summary>
    internal const float Width = BottomBarLayout.VitalsClusterWidth;

    /// <summary>Height and widest width of the caption pill.</summary>
    internal const float PillHeight = 14f;

    internal const float PillMaxWidth = 128f;

    private const float PillGap = 3f;
    private const float BadgeSize = 10f;

    private VitalsLayout(float x, float y)
    {
        this.Hp = new RectangleF(x, y, BarWidth, BarHeight);
        this.Mp = new RectangleF(this.Hp.Right + Gap, y, BarWidth, BarHeight);
        this.Stamina = new RectangleF(x, this.Hp.Bottom + ThinBarGap, this.Mp.Right - x, ThinBarHeight);
        this.Food = new RectangleF(this.Mp.Right + Gap, y, TileWidth, ClusterHeight);
        this.Rest = new RectangleF(this.Food.Right + Gap, y, TileWidth, ClusterHeight);
    }

    internal RectangleF Hp { get; }

    internal RectangleF Mp { get; }

    internal RectangleF Stamina { get; }

    internal RectangleF Food { get; }

    internal RectangleF Rest { get; }

    /// <summary>Gets the badge on the top-right corner of the rest tile.</summary>
    internal RectangleF CosinessBadge => new(this.Rest.Right - BadgeSize + 2f, this.Rest.Y - 3f, BadgeSize, BadgeSize);

    /// <summary>Gets the cluster whose left edge is <paramref name="x"/> and top is <paramref name="y"/>.</summary>
    internal static VitalsLayout At(float x, float y) => new(x, y);

    /// <summary>Gets the caption pill over the tiles, as wide as its text needs and no wider than <see cref="PillMaxWidth"/>.</summary>
    internal RectangleF Pill(float width)
    {
        float w = MathF.Min(PillMaxWidth, width);
        return new RectangleF(this.Rest.Right - w, this.Rest.Y - PillGap - PillHeight, w, PillHeight);
    }
}
