// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>Where an amount of gold stands at the right end of a line, and the room a row's words must leave it.</summary>
internal static class AuctionPrices
{
    public static Vector2 RightOf(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - UiMetrics.Space2 - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));

    public static float Room(in HudWindowFrame f, long gold) => MoneyText.Measure(f.Skin, f.Font, gold) + UiMetrics.Space3;

    /// <summary>Gets that room for a price that may not be payable: its cross stands in it too, a step nearer the words.</summary>
    public static float Room(in HudWindowFrame f, long gold, bool affordable) =>
        affordable ? Room(in f, gold) : Room(in f, gold) + MoneyText.Indent(f.Skin, affordable) - UiMetrics.Space1;
}
