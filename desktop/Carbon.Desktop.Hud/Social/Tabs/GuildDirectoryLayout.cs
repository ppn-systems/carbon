// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Where the guild directory stands: search, sorting, list and pager on the left, the chosen guild on the right.</summary>
internal readonly record struct GuildDirectoryLayout(
    RectangleF ListCard,
    RectangleF Search,
    RectangleF SortRow,
    RectangleF List,
    RectangleF Pager,
    RectangleF Total,
    RectangleF DetailCard,
    RectangleF Apply)
{
    public const int SortCount = 4;

    private const float PagerWidth = 140f;
    private const float ApplyHeight = 32f;

    public static GuildDirectoryLayout For(in RectangleF body)
    {
        SocialModalLayout.SplitColumns(in body, out RectangleF left, out RectangleF right);
        RectangleF inner = SocialModalLayout.Inner(in left);
        RectangleF search = new(inner.X, inner.Y, inner.Width, UiTextField.Height);
        RectangleF sorts = new(inner.X, search.Bottom + UiMetrics.Space2, inner.Width, UiChip.Height);
        RectangleF pager = new(inner.X, inner.Bottom - UiPager.Height, PagerWidth, UiPager.Height);
        RectangleF total = new(pager.Right + UiMetrics.Space2, pager.Y, inner.Right - pager.Right - UiMetrics.Space2, UiPager.Height);
        float listTop = sorts.Bottom + UiMetrics.Space2;
        RectangleF list = new(inner.X, listTop, inner.Width, pager.Y - UiMetrics.Space2 - listTop);
        RectangleF detail = SocialModalLayout.Inner(in right);
        return new GuildDirectoryLayout(
            left, search, sorts, list, pager, total, right, new RectangleF(detail.X, detail.Bottom - ApplyHeight, detail.Width, ApplyHeight));
    }

    public RectangleF Sort(GuildDirectorySort sort)
    {
        float width = MathF.Floor((this.SortRow.Width - (UiMetrics.Space1 * (SortCount - 1))) / SortCount);
        return new RectangleF(this.SortRow.X + ((int)sort * (width + UiMetrics.Space1)), this.SortRow.Y, width, this.SortRow.Height);
    }
}
