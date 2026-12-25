// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Where the blocked page stands: the list on the left and what a block does on the right.</summary>
internal readonly record struct BlockedLayout(RectangleF ListCard, RectangleF List, RectangleF InfoCard)
{
    private const float HeaderHeight = 24f;
    private const float ButtonWidth = 88f;
    private const float ButtonHeight = 26f;

    public static BlockedLayout For(in RectangleF content)
    {
        SocialModalLayout.SplitColumns(in content, out RectangleF left, out RectangleF right);
        RectangleF inner = SocialModalLayout.Inner(in left);
        return new BlockedLayout(left, new RectangleF(inner.X, inner.Y + HeaderHeight, inner.Width, inner.Height - HeaderHeight), right);
    }

    public static RectangleF Unblock(in RectangleF row) => new(
        row.Right - UiMetrics.Space2 - ButtonWidth, row.Y + ((row.Height - ButtonHeight) * 0.5f), ButtonWidth, ButtonHeight);
}
