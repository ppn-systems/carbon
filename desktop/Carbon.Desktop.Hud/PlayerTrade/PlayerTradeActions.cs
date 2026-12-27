// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Trading;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>
/// The gold steps and the Lock, Confirm and Cancel buttons of a trade. Only the step that can be taken next is ember: Lock
/// while my offer is open, then Confirm once the countdown is over.
/// </summary>
internal sealed class PlayerTradeActions
{
    private static readonly string[] s_chips = ["+1", "+10", "+100", "+1,000"];
    private static readonly ColorRgba s_countdown = UiPalette.EmberLight;

    private readonly CachedLabel<(int Seconds, int Version)> _countdown = new();

    public void DrawSkin(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, DateTimeOffset now, bool pointerDown)
    {
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = layout.GoldChip(i);
            UiButton.Draw(f.SpriteBatch, f.Skin, in chip, UiButtonKind.Secondary, UiButton.Resolve(in chip, f.Mouse, pointerDown, !trade.MyLocked));
        }

        foreach (PlayerTradeTarget target in (ReadOnlySpan<PlayerTradeTarget>)[PlayerTradeTarget.Lock, PlayerTradeTarget.Confirm, PlayerTradeTarget.Cancel])
        {
            RectangleF button = layout.Button(target);
            UiButton.Draw(f.SpriteBatch, f.Skin, in button, Kind(trade, target, now), State(in f, trade, target, in button, now, pointerDown));
        }
    }

    public void DrawGeometry(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, DateTimeOffset now)
    {
        float left = trade.ConfirmSecondsLeft(now);
        if (trade.Phase == PlayerTradePhase.Locked && left > 0f)
        {
            // The countdown fills the Confirm button from the left.
            RectangleF confirm = layout.Button(PlayerTradeTarget.Confirm);
            float share = 1f - Math.Clamp(left / TradeAgreement.ConfirmCountdownSeconds, 0f, 1f);
            f.Geometry.FillRectangle(new RectangleF(confirm.X + 4f, confirm.Bottom - 7f, (confirm.Width - 8f) * share, 3f), s_countdown);
        }
    }

    public void DrawText(in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, DateTimeOffset now, bool pointerDown)
    {
        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            RectangleF chip = layout.GoldChip(i);
            string label = i < s_chips.Length ? s_chips[i] : GameText.Get("player_trade.gold_clear");
            UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in chip, UiButton.Resolve(in chip, f.Mouse, pointerDown, !trade.MyLocked));
        }

        this.DrawLabel(in f, in layout, trade, PlayerTradeTarget.Lock, GameText.Get(trade.MyLocked ? "player_trade.unlock" : "player_trade.lock"), now, pointerDown);
        this.DrawLabel(in f, in layout, trade, PlayerTradeTarget.Confirm, this.ConfirmLabel(trade, now), now, pointerDown);
        this.DrawLabel(in f, in layout, trade, PlayerTradeTarget.Cancel, GameText.Get("player_trade.cancel"), now, pointerDown);
    }

    private static UiButtonKind Kind(PlayerTradeView trade, PlayerTradeTarget target, DateTimeOffset now)
    {
        bool next = (target == PlayerTradeTarget.Lock && !trade.MyLocked)
            || (target == PlayerTradeTarget.Confirm && trade.CanConfirm(now) && !trade.MyConfirmed);
        return next ? UiButtonKind.Primary : UiButtonKind.Secondary;
    }

    private static UiButtonState State(
        in HudWindowFrame f, PlayerTradeView trade, PlayerTradeTarget target, in RectangleF button, DateTimeOffset now, bool pointerDown) =>
        UiButton.Resolve(in button, f.Mouse, pointerDown, target != PlayerTradeTarget.Confirm || (trade.CanConfirm(now) && !trade.MyConfirmed));

    private string ConfirmLabel(PlayerTradeView trade, DateTimeOffset now)
    {
        float left = trade.ConfirmSecondsLeft(now);
        return trade.Phase == PlayerTradePhase.Locked && left > 0f
            ? _countdown.Get(
                ((int)MathF.Ceiling(left), GameText.Current.Version),
                static key => GameText.Format("player_trade.confirm_in", new TextArg("seconds", key.Seconds)))
            : GameText.Get("player_trade.confirm");
    }

    private void DrawLabel(
        in HudWindowFrame f, in PlayerTradeLayout layout, PlayerTradeView trade, PlayerTradeTarget target, string label, DateTimeOffset now, bool pointerDown)
    {
        RectangleF button = layout.Button(target);
        UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in button, State(in f, trade, target, in button, now, pointerDown));
    }
}
