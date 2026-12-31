// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>What the wheel can give: the grand prizes by name, the others as cells under them.</summary>
internal sealed class LuckyWheelPrizeList
{
    private readonly IWorldInventoryView _inventory;

    internal LuckyWheelPrizeList(IWorldInventoryView inventory) => _inventory = inventory;

    private const int GrandPrizes = 2;

    private readonly ItemCellState[] _cells = new ItemCellState[32];
    private readonly int[] _grand = new int[GrandPrizes];
    private readonly int[] _others = new int[32];
    private int _grandCount;
    private int _otherCount;

    /// <summary>Sorts the wheel's prizes and finds the one under the pointer: its wedge, or -1.</summary>
    public int Read(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, out RectangleF anchor)
    {
        _grandCount = 0;
        _otherCount = 0;
        for (int i = 0; i < table.Wedges.Length && i < _cells.Length; i++)
        {
            _cells[i] = LuckyWheelPrize.Cell(_inventory.Items.Rules, table.Wedges[i]);
            if (table.Wedges[i].IsJackpot && _grandCount < GrandPrizes)
            {
                _grand[_grandCount++] = i;
            }
            else
            {
                _others[_otherCount++] = i;
            }
        }

        anchor = default;
        if (f.Mouse is not { } at)
        {
            return -1;
        }

        for (int i = 0; i < _grandCount; i++)
        {
            if (layout.Grand(i).Contains(at))
            {
                anchor = layout.Grand(i);
                return _grand[i];
            }
        }

        CellGrid grid = layout.Prizes(_otherCount);
        if (grid.TryHit(at, out int cell))
        {
            anchor = grid.SlotRect(cell);
            return _others[cell];
        }

        return -1;
    }

    public void DrawSkin(in HudWindowFrame f, in LuckyWheelLayout layout, int hovered)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.PrizeCard);
        for (int i = 0; i < _grandCount; i++)
        {
            ItemCell.Draw(f.SpriteBatch, f.Skin, layout.Grand(i), _cells[_grand[i]] with { Hover = hovered == _grand[i] });
        }

        CellGrid grid = layout.Prizes(_otherCount);
        for (int i = 0; i < _otherCount; i++)
        {
            ItemCell.Draw(f.SpriteBatch, f.Skin, grid.SlotRect(i), _cells[_others[i]] with { Hover = hovered == _others[i] });
        }
    }

    public void DrawIcons(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table)
    {
        for (int i = 0; i < _grandCount; i++)
        {
            LuckyWheelPrize.DrawIcon(
                f.Geometry, f.Art, layout.Grand(i), in _cells[_grand[i]], table.Wedges[_grand[i]], f.AnimTime, f.Quality);
        }

        CellGrid grid = layout.Prizes(_otherCount);
        for (int i = 0; i < _otherCount; i++)
        {
            LuckyWheelPrize.DrawIcon(
                f.Geometry, f.Art, grid.SlotRect(i), in _cells[_others[i]], table.Wedges[_others[i]], f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table)
    {
        RectangleF grandCaption = layout.GrandCaption;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in grandCaption, GameText.Get("lucky_wheel.grand_prizes"));
        for (int i = 0; i < _grandCount; i++)
        {
            LuckyWheelWedge wedge = table.Wedges[_grand[i]];
            RectangleF cell = layout.Grand(i);
            ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in cell, in _cells[_grand[i]]);
            float x = cell.Right + UiMetrics.Space2;
            RectangleF name = new(x, cell.Y + 8f, layout.PrizeCard.Right - UiMetrics.CardInset - x, cell.Height - 16f);
            _ = TwoLineText.Draw(
                f.SpriteBatch, f.Font, LuckyWheelPrize.Name(_inventory, wedge), in name,
                ItemRarityColors.GetTitle(LuckyWheelPrize.Rarity(_inventory.Items.Rules, wedge)), centered: false);
        }

        RectangleF caption = layout.PrizeCaption;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in caption, GameText.Get("lucky_wheel.prizes"));
        CellGrid grid = layout.Prizes(_otherCount);
        for (int i = 0; i < _otherCount; i++)
        {
            ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, grid.SlotRect(i), in _cells[_others[i]]);
        }
    }
}
