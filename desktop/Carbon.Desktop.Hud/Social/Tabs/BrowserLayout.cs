// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The head of the guild page of a player in no guild: directory or founding, and the refresh button.</summary>
internal readonly record struct BrowserLayout(RectangleF Directory, RectangleF Create, RectangleF Refresh, RectangleF Body)
{
    private const float ModeWidth = 190f;
    private const float RefreshWidth = 80f;

    public static BrowserLayout For(in RectangleF content)
    {
        RectangleF directory = new(content.X, content.Y, ModeWidth, UiChip.Height);
        RectangleF create = new(directory.Right + UiMetrics.Space1, content.Y, ModeWidth, UiChip.Height);
        RectangleF refresh = new(content.Right - RefreshWidth, content.Y, RefreshWidth, UiChip.Height);
        float bodyTop = directory.Bottom + UiMetrics.WindowCardGap;
        return new BrowserLayout(directory, create, refresh, new RectangleF(content.X, bodyTop, content.Width, content.Bottom - bodyTop));
    }
}
