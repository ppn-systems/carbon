// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>Where an amount of gold stands at the right end of a line, and the room a row's words must leave it.</summary>
internal static class AuctionPrices
{
    public static Vector2 RightOf(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - UiMetrics.Space2 - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));

    public static float Room(in HudWindowFrame f, long gold) => MoneyText.Measure(f.Skin, f.Font, gold) + UiMetrics.Space3;
}
