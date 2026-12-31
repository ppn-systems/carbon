// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>The open filter list, over everything else: the present choice marked, the keyboard's or pointer's lit.</summary>
internal static class AuctionFilterList
{
    public static void Render(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view)
    {
        if (view.Open == AuctionFilter.None)
        {
            return;
        }

        RectangleF list = layout.List(view.Open);
        int current = AuctionFilterChoices.Current(view.Open, view);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        f.Skin.DrawFill(f.SpriteBatch, in list, UiPalette.WindowFill);
        f.Skin.DrawRing(f.SpriteBatch, in list, 1f, UiPalette.HoverBracket);
        for (int i = 0; i < view.Labels.Choices.Length; i++)
        {
            RectangleF option = layout.Option(view.Open, i);
            bool hover = f.Mouse is { } at ? option.Contains(at) || (i == view.Highlight && !list.Contains(at)) : i == view.Highlight;
            UiRow.Draw(f.SpriteBatch, f.Skin, in option, hover, i == current);
        }

        for (int i = 0; i < view.Labels.Choices.Length; i++)
        {
            RectangleF option = layout.Option(view.Open, i);
            AuctionWords.Left(in f, view.Labels.Choices[i], option.X + UiMetrics.Space3, in option, i == current ? UiPalette.TextWarm : UiPalette.TextPrimary);
        }

        f.SpriteBatch.End();
    }
}
