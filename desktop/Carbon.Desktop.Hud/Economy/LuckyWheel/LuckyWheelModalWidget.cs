// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>
/// The Celestial Lucky Wheel window (ADR-082): the wheel, the list of its prizes, the spin buttons and what was won. The
/// card of a prize hangs beside it, and no drop-rate weight is shown.
/// </summary>
internal sealed class LuckyWheelModalWidget
{
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;
    private readonly ILuckyWheelSession _luckyWheel;

    internal LuckyWheelModalWidget(IWorldCombatView combat, IWorldInventoryView inventory, IWorldEconomyView economy, ILuckyWheelSession luckyWheel, ItemCardFactory cards)
    {
        _combat = combat;
        _inventory = inventory;
        _luckyWheel = luckyWheel;
        _header = new LuckyWheelHeader(inventory, economy, combat);
        _prizes = new LuckyWheelPrizeList(inventory);
        _showcase = new LuckyWheelShowcase(inventory);
        _card = cards.Card(comparesHeld: false);
    }

    public enum ActionKind : byte
    {
        None = 0,
        SpinSingle = 1,
        SpinMulti = 2,
        SkipAnimation = 3,
        DismissShowcase = 4,
    }

    private readonly ItemCardPopup _card;
    private readonly List<UiTextLine> _currencyTooltipLines = new(2);
    private int _cachedCurrencyTipWedge = -1;
    private int _cachedCurrencyTipLocale = -1;

    private readonly CachedLabel<(int Cost, int Version)> _spinOneLabel = new();
    private readonly CachedLabel<(int Count, int Cost, int Version)> _spinMultiLabel = new();
    private readonly LuckyWheelSpin _spin = new();
    private readonly LuckyWheelStatus _status = new();
    private readonly LuckyWheelHeader _header;
    private readonly LuckyWheelPrizeList _prizes;
    private readonly LuckyWheelShowcase _showcase;

    private bool _lacksSingle;
    private bool _lacksMulti;

    /// <summary>Gets whether the wheel is currently playing a spin deceleration animation.</summary>
    public bool IsSpinning => _spin.IsSpinning;

    /// <summary>Gets whether the post-spin reward showcase card is open over the wheel.</summary>
    public bool IsShowcaseOpen => _spin.IsShowcaseOpen;

    /// <summary>Resets transient showcase/error state when the player opens the Fortune Teller's wheel.</summary>
    public void OnOpened(ILuckyWheelSession luckyWheel) => _spin.Reset(luckyWheel);

    /// <summary>Skips an active spin animation (or dismisses the reward showcase) on Escape; returns <see langword="true"/> when consumed.</summary>
    public bool HandleEscape(IWorldInventoryView inventory) => _spin.HandleEscape(inventory);

    /// <summary>Drains one-shot audio flags produced since the last frame.</summary>
    public void ConsumeAudioFlags(
        out bool pegTick,
        out bool spinStarted,
        out bool spinLanded,
        out bool jackpotLanded,
        out bool spinRefused) =>
        _spin.ConsumeAudioFlags(out pegTick, out spinStarted, out spinLanded, out jackpotLanded, out spinRefused);

    public ActionKind TryHandleClick(
        IWorldCombatView combat, IWorldInventoryView inventory, ILuckyWheelSession luckyWheel,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out byte requestedSpinCount)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(luckyWheel);
        requestedSpinCount = 0;

        LuckyWheelTable table = inventory.Items.Rules.LuckyWheel;
        LuckyWheelLayout layout = LuckyWheelLayout.For(viewportWidth, viewportHeight);

        if (_spin.IsSpinning)
        {
            if (layout.Skip.Contains(mousePos))
            {
                _spin.Finish(table);
                return ActionKind.SkipAnimation;
            }

            return ActionKind.None;
        }

        if (_spin.IsShowcaseOpen && layout.Dismiss.Contains(mousePos))
        {
            _spin.DismissShowcase();
            return ActionKind.DismissShowcase;
        }

        if (luckyWheel.IsPending)
        {
            return ActionKind.None;
        }

        if (layout.SpinOne.Contains(mousePos))
        {
            return this.RequestSpin(combat, inventory, table, table.SingleSpinCost, 1, ActionKind.SpinSingle, out requestedSpinCount);
        }

        if (layout.SpinMany.Contains(mousePos))
        {
            byte multi = (byte)Math.Clamp(table.MultiSpinCount, 2, 32);
            return this.RequestSpin(combat, inventory, table, table.MultiSpinCost, multi, ActionKind.SpinMulti, out requestedSpinCount);
        }

        return ActionKind.None;
    }

    private ActionKind RequestSpin(IWorldCombatView combat, IWorldInventoryView inventory, LuckyWheelTable table, int cost, byte spins,
        ActionKind kind, out byte requestedSpinCount)
    {
        requestedSpinCount = 0;
        switch (CheckSpin(combat, inventory, table, cost, spins))
        {
            case LuckyWheelSpinCheck.MissingTickets:
                _spin.Refuse(LuckyWheelError.InsufficientTickets, cost);
                return ActionKind.None;
            case LuckyWheelSpinCheck.BagFull:
                _spin.Refuse(LuckyWheelError.InventoryFull, spins);
                return ActionKind.None;
            case LuckyWheelSpinCheck.Ok:
            default:
                _spin.ClearForRequest(spins);
                requestedSpinCount = spins;
                return kind;
        }
    }

    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        LuckyWheelTable table = _inventory.Items.Rules.LuckyWheel;
        _spin.Advance(_luckyWheel, table, f.AnimTime);

        LuckyWheelLayout layout = LuckyWheelLayout.For(f.ViewportWidth, f.ViewportHeight);
        bool pending = _luckyWheel.IsPending;
        _lacksSingle = CheckSpin(_combat, _inventory, table, table.SingleSpinCost, 1) == LuckyWheelSpinCheck.MissingTickets;
        _lacksMulti = CheckSpin(_combat, _inventory, table, table.MultiSpinCost, table.MultiSpinCount) == LuckyWheelSpinCheck.MissingTickets;

        int hovered = _prizes.Read(in f, in layout, table, out RectangleF anchor);
        bool showcase = _spin.IsShowcaseOpen && _spin.Wedges.Length > 0;
        int onWheel = !showcase && f.Mouse is { } at ? LuckyWheelDisc.WedgeAt(in layout, at, table.Wedges.Length, _spin.WheelAngle) : -1;
        if (onWheel >= 0)
        {
            hovered = onWheel;
            anchor = LuckyWheelDisc.IconRect(in layout, onWheel, table.Wedges.Length, _spin.WheelAngle);
        }

        if (showcase)
        {
            int won = _showcase.Read(in f, in layout, table, _spin, out RectangleF wonAt);
            if (won >= 0)
            {
                hovered = won;
                anchor = wonAt;
            }
        }

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawSkin(in f, in layout, hovered, pending, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        this.DrawIcons(in f, in layout, table, onWheel);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        bool statusCut = this.DrawText(in f, in layout, table, showcase, pending, pointerDown, out string status);
        f.SpriteBatch.End();

        if (showcase)
        {
            _showcase.Draw(in f, in layout, pointerDown);
        }

        if (statusCut && f.Mouse is { } point && layout.Status.Contains(point))
        {
            f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
            RectangleF line = layout.Status;
            TextTip.Draw(f.SpriteBatch, f.Skin, f.Font, status, in line, f.ViewportWidth, f.ViewportHeight);
            f.SpriteBatch.End();
        }

        this.DrawCard(in f, table, hovered, in anchor);
    }

    private void DrawSkin(
        in HudWindowFrame f, in LuckyWheelLayout layout, int hovered, bool pending, bool pointerDown)
    {
        RectangleF panel = layout.Window;
        RectangleF close = layout.Close;
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.WheelCard);
        _header.DrawSkin(in f, in layout);
        _prizes.DrawSkin(in f, in layout, hovered);
        if (_spin.IsSpinning)
        {
            Button(in f, layout.Skip, UiButtonKind.Secondary, pointerDown, enabled: true);
            return;
        }

        bool ready = !pending;
        Button(in f, layout.SpinOne, UiButtonKind.Primary, pointerDown, ready && !_lacksSingle);
        Button(in f, layout.SpinMany, UiButtonKind.Primary, pointerDown, ready && !_lacksMulti);
    }

    private void DrawIcons(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, int onWheel)
    {
        RectangleF panel = layout.Window;
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        _header.DrawIcons(in f, in layout, table);
        LuckyWheelDisc.DrawGeometry(in f, in layout, _inventory.Items.Rules, table, _spin, onWheel);
        _prizes.DrawIcons(in f, in layout, table);
        if (_spin.IsSpinning)
        {
            return;
        }

        if (_lacksSingle)
        {
            UiGlyphs.DrawLacking(f.Geometry, LackingRect(layout.SpinOne));
        }

        if (_lacksMulti)
        {
            UiGlyphs.DrawLacking(f.Geometry, LackingRect(layout.SpinMany));
        }
    }

    // Returns whether the status line is cut, so that the caller tells it whole.
    private bool DrawText(
        in HudWindowFrame f,
        in LuckyWheelLayout layout,
        LuckyWheelTable table,
        bool showcase,
        bool pending,
        bool pointerDown,
        out string status)
    {
        RectangleF panel = layout.Window;
        UiWindowFrame.DrawTitle(
            f.SpriteBatch, f.Font, GameText.Get("lucky_wheel.title"), panel.X + UiMetrics.WindowInset + UiMetrics.Space1, panel.Y,
            panel.Width - 80f);
        _header.DrawText(in f, in layout, CountTickets(_inventory, table.TicketItemId));
        _prizes.DrawText(in f, in layout, table);
        if (!showcase)
        {
            LuckyWheelDisc.DrawAmounts(in f, in layout, table, _spin);
        }

        (status, ColorRgba color) = _status.Resolve(_inventory, table, _spin, pending);
        RectangleF statusBox = layout.Status;
        bool cut = status.Length > 0 && TwoLineText.Draw(f.SpriteBatch, f.Font, status, in statusBox, color, centered: true);

        if (_spin.IsSpinning)
        {
            Label(in f, layout.Skip, GameText.Get("lucky_wheel.skip_spin"), pointerDown, enabled: true);
            return cut;
        }

        bool ready = !pending;
        int version = GameText.Current.Version;
        string one = _spinOneLabel.Get(
            (table.SingleSpinCost, version), static k => GameText.Format("lucky_wheel.spin_one", new TextArg("cost", k.Cost)));
        Label(in f, layout.SpinOne, one, pointerDown, ready && !_lacksSingle);
        string many = _spinMultiLabel.Get(
            (table.MultiSpinCount, table.MultiSpinCost, version),
            static k => GameText.Format("lucky_wheel.spin_multi", new TextArg("count", k.Count), new TextArg("cost", k.Cost)));
        Label(in f, layout.SpinMany, many, pointerDown, ready && !_lacksMulti);
        return cut;
    }

    // The card of an item, or the two lines of a currency, beside the prize under the pointer.
    private void DrawCard(in HudWindowFrame f, LuckyWheelTable table, int hovered, in RectangleF anchor)
    {
        if ((uint)hovered >= (uint)table.Wedges.Length)
        {
            _card.Hide();
            return;
        }

        LuckyWheelWedge wedge = table.Wedges[hovered];
        if (wedge.RewardKind == LuckyWheelRewardKind.Item && wedge.ItemId != 0U)
        {
            float maxDurability = _inventory.Items.Rules.Items.TryGet(wedge.ItemId, out ItemArchetype? item) ? item.MaxDurability : 0f;
            ItemSlot preview = new(wedge.ItemId, Math.Max(1, wedge.Amount), Durability: maxDurability);
            _card.Render(f.CardSurface, in preview, in anchor);
            return;
        }

        _card.Hide();
        this.DrawCurrencyTip(in f, wedge, in anchor);
    }

    private void DrawCurrencyTip(in HudWindowFrame f, LuckyWheelWedge wedge, in RectangleF anchor)
    {
        int version = GameText.Current.Version;
        if (_cachedCurrencyTipWedge != wedge.Index || _cachedCurrencyTipLocale != version)
        {
            _cachedCurrencyTipWedge = wedge.Index;
            _cachedCurrencyTipLocale = version;
            _currencyTooltipLines.Clear();
            string title = string.Concat(
                LuckyWheelPrize.Name(_inventory, wedge), " x", GameText.Numbers.Quantity(wedge.Amount));
            _currencyTooltipLines.Add(new UiTextLine(title, ItemRarityColors.GetTitle(wedge.Rarity)));
            _currencyTooltipLines.Add(new UiTextLine(ItemRarities.NameOf(wedge.Rarity), UiPalette.TextMuted));
        }

        RectangleF box = UiLineCard.Place(_currencyTooltipLines, f.Fonts, in anchor, f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiLineCard.Draw(f.SpriteBatch, f.Skin, in box, ItemRarityColors.GetBorder(wedge.Rarity));
        UiLineCard.DrawText(f.SpriteBatch, f.Fonts, _currencyTooltipLines, in box);
        f.SpriteBatch.End();
    }

    private static void Button(in HudWindowFrame f, RectangleF rect, UiButtonKind kind, bool pointerDown, bool enabled) =>
        UiButton.Draw(f.SpriteBatch, f.Skin, in rect, kind, UiButton.Resolve(in rect, f.Mouse, pointerDown, enabled));

    private static void Label(in HudWindowFrame f, RectangleF rect, string label, bool pointerDown, bool enabled) =>
        UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in rect, UiButton.Resolve(in rect, f.Mouse, pointerDown, enabled));

    private static LuckyWheelSpinCheck CheckSpin(IWorldCombatView combat, IWorldInventoryView inventory, LuckyWheelTable table, int cost, int spins)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        Span<ItemSlot> staged = stackalloc ItemSlot[PlayerInventoryLayout.BagLimit];
        inventory.CopyInventorySlots(slots);
        InventoryDraft bag = InventoryDraft.Begin(slots[..PlayerInventoryLayout.BagLimit], staged);
        return table.CheckSpin(in bag, cost, spins, combat.IsLocalPlayerCreative);
    }

    private static int CountTickets(IWorldInventoryView inventory, uint ticketItemId)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        return InventoryDraft.Begin(slots[..PlayerInventoryLayout.BagLimit], stackalloc ItemSlot[PlayerInventoryLayout.BagLimit]).Count(ticketItemId);
    }

    /// <summary>Gets the box of the "cannot pay" mark inside a spin button.</summary>
    public static RectangleF LackingRect(RectangleF button) => new(button.X + 10f, button.Y + ((button.Height - 14f) * 0.5f), 14f, 14f);
}
