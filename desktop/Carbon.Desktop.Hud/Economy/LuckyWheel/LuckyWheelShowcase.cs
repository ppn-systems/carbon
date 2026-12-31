// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>What was won, over the wheel: one prize with its name, or the ten of a long spin, and Continue.</summary>
internal sealed class LuckyWheelShowcase
{
    private readonly IWorldInventoryView _inventory;

    internal LuckyWheelShowcase(IWorldInventoryView inventory) => _inventory = inventory;

    private const int MostWon = 10;

    private readonly ItemCellState[] _cells = new ItemCellState[MostWon];
    private readonly LuckyWheelWedge[] _won = new LuckyWheelWedge[MostWon];
    private readonly CachedText _title = new();
    private int _count;

    /// <summary>Reads the prizes and returns the one under the pointer as its wedge, or -1.</summary>
    public int Read(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, LuckyWheelSpin spin, out RectangleF anchor)
    {
        _count = 0;
        for (int i = 0; i < spin.Wedges.Length && _count < MostWon; i++)
        {
            if (spin.Wedges[i] < table.Wedges.Length)
            {
                _won[_count] = table.Wedges[spin.Wedges[i]];
                _cells[_count] = LuckyWheelPrize.Cell(_inventory.Items.Rules, _won[_count]);
                _count++;
            }
        }

        anchor = default;
        for (int i = 0; i < _count; i++)
        {
            if (f.Mouse is { } at && layout.Won(i, _count).Contains(at))
            {
                anchor = layout.Won(i, _count);
                _cells[i] = _cells[i] with { Hover = true };
                return _won[i].Index;
            }
        }

        return -1;
    }

    public void Draw(in HudWindowFrame f, in LuckyWheelLayout layout, bool pointerDown)
    {
        RectangleF card = layout.Showcase;
        RectangleF dismiss = layout.Dismiss;
        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawDialog(f.Geometry, in card, f.Skin.Requests.SoftShadows);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        for (int i = 0; i < _count; i++)
        {
            ItemCell.Draw(f.SpriteBatch, f.Skin, layout.Won(i, _count), in _cells[i]);
        }

        UiButton.Draw(f.SpriteBatch, f.Skin, in dismiss, UiButtonKind.Primary, UiButton.Resolve(in dismiss, f.Mouse, pointerDown));
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        for (int i = 0; i < _count; i++)
        {
            LuckyWheelPrize.DrawIcon(f.Geometry, f.Art, layout.Won(i, _count), in _cells[i], _won[i], f.AnimTime, f.Quality);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, in layout);
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get("lucky_wheel.continue"), in dismiss, UiButton.Resolve(in dismiss, f.Mouse, pointerDown));
        f.SpriteBatch.End();
    }

    private void DrawText(in HudWindowFrame f, in LuckyWheelLayout layout)
    {
        RectangleF card = layout.Showcase;
        string title = _count == 1
            ? GameText.Get("lucky_wheel.reward_title_one")
            : _title.Format("lucky_wheel.reward_title_multi", new TextArg("count", _count));
        LuckyWheelWords.Center(in f, title, in card, card.Y + 16f, UiPalette.GoldText, UiMetrics.TitleScale);
        for (int i = 0; i < _count; i++)
        {
            ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, layout.Won(i, _count), in _cells[i]);
        }

        if (_count != 1)
        {
            return;
        }

        LuckyWheelWedge wedge = _won[0];
        float under = layout.Won(0, 1).Bottom;
        LuckyWheelWords.Center(
            in f, LuckyWheelPrize.Name(_inventory, wedge), in card, under + 20f,
            ItemRarityColors.GetTitle(LuckyWheelPrize.Rarity(_inventory.Items.Rules, wedge)), UiMetrics.TitleScale);
        Span<char> amount = stackalloc char[NumberText.MaxLength + 1];
        amount[0] = 'x';
        int digits = GameText.Numbers.Quantity(wedge.Amount, amount[1..]);
        LuckyWheelWords.Center(in f, amount[..(digits + 1)], in card, under + 50f, UiPalette.TextWarm);
        LuckyWheelWords.Center(
            in f, ItemRarities.NameOf(LuckyWheelPrize.Rarity(_inventory.Items.Rules, wedge)), in card, under + 76f, UiPalette.TextMuted);
    }
}
