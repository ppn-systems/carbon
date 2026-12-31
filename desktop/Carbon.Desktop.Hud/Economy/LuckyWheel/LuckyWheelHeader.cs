// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>The strip over the wheel: the tickets held on the left, the purse on the right.</summary>
internal sealed class LuckyWheelHeader
{
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;
    private readonly IWorldCombatView _combat;

    internal LuckyWheelHeader(IWorldInventoryView inventory, IWorldEconomyView economy, IWorldCombatView combat)
    {
        _inventory = inventory;
        _economy = economy;
        _combat = combat;
    }

    private const float PurseGap = 16f;
    private const float IconCell = 24f;

    private readonly CachedLabel<(int Count, bool Creative, int Version)> _tickets = new();

    public void DrawSkin(in HudWindowFrame f, in LuckyWheelLayout layout)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Strip);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, this.GoldAt(in f, in layout), diamond: false);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, this.DiamondsAt(in f, in layout), diamond: true);
    }

    public void DrawIcons(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table)
    {
        RectangleF strip = layout.Strip;
        RectangleF cell = new(
            strip.X + 6f, strip.Y + (strip.Height * 0.5f) - (IconCell * ItemCell.IconCenterShare), IconCell, IconCell);
        ItemCell.DrawIcon(f.Geometry, f.Art, in cell, ItemCellState.OfStack(_inventory.Items.Rules, table.TicketItemId), f.AnimTime, f.Quality);
    }

    public void DrawText(in HudWindowFrame f, in LuckyWheelLayout layout, int tickets)
    {
        RectangleF strip = layout.Strip;
        string held = _tickets.Get(
            (tickets, _combat.IsLocalPlayerCreative, GameText.Current.Version),
            static k => k.Creative
                ? GameText.Get("lucky_wheel.tickets_creative")
                : GameText.Format("lucky_wheel.tickets_owned", new TextArg("count", k.Count)));
        LuckyWheelWords.At(in f, held, strip.X + 36f, strip.Y + 6f, UiPalette.GoldText);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, _economy.LocalPlayerGold, this.GoldAt(in f, in layout), diamond: false);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, _economy.LocalPlayerDiamonds, this.DiamondsAt(in f, in layout), diamond: true);
    }

    private Vector2 DiamondsAt(in HudWindowFrame f, in LuckyWheelLayout layout)
    {
        RectangleF strip = layout.Strip;
        float width = MoneyText.Measure(f.Skin, f.Font, _economy.LocalPlayerDiamonds);
        return new Vector2(MathF.Floor(strip.Right - UiMetrics.CardInset - width), strip.Y + (strip.Height * 0.5f));
    }

    private Vector2 GoldAt(in HudWindowFrame f, in LuckyWheelLayout layout)
    {
        Vector2 diamonds = this.DiamondsAt(in f, in layout);
        return new Vector2(diamonds.X - PurseGap - MoneyText.Measure(f.Skin, f.Font, _economy.LocalPlayerGold), diamonds.Y);
    }
}
