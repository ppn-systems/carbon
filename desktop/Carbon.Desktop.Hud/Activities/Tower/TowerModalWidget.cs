// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Activities.Tower;

/// <summary>
/// The Tower Keeper's window (ADR-095): the best floor, the floors a run may start on, and this week's milestone rewards.
/// Everything shown comes from the server's last reply.
/// </summary>
internal sealed class TowerModalWidget
{
    private readonly ITowerSession _tower;

    internal TowerModalWidget(ITowerSession tower, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _tower = tower;
        _rewards = CreateRewards(inventory, cards);
    }

    private readonly CachedLabel<(int Floor, int Version)> _best = new();
    private readonly CachedLabel<(int Floor, int Version)>[] _floors = CachedLabel<(int Floor, int Version)>.Rows(TowerRules.MilestoneCount);
    private readonly CachedLabel<(int Floor, int Version)>[] _titles = CachedLabel<(int Floor, int Version)>.Rows(TowerRules.MilestoneCount);
    private readonly RewardCells[] _rewards;

    public static int StartFloor(int index) => 1 + (index * TowerRules.MilestoneFloors);

    /// <summary>What a click asks for, if anything.</summary>
    /// <param name="view">The server's state.</param>
    /// <param name="panel">The window rectangle.</param>
    /// <param name="mouse">The click.</param>
    /// <param name="floor">The floor to start on or to claim.</param>
    /// <returns><see cref="TowerClick.Enter"/>, <see cref="TowerClick.Claim"/>, or <see cref="TowerClick.None"/>.</returns>
    public static TowerClick HitTest(in TowerView view, in RectangleF panel, Vector2 mouse, out byte floor)
    {
        floor = 0;
        if (!view.HasProgress)
        {
            return TowerClick.None;
        }

        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            if (TowerWindowLayout.Start(in panel, i).Contains(mouse) && TowerRules.CanStartAt(StartFloor(i), view.HighestFloor))
            {
                floor = (byte)StartFloor(i);
                return TowerClick.Enter;
            }

            RectangleF row = TowerWindowLayout.Row(in panel, i);
            if (TowerWindowLayout.Claim(in row).Contains(mouse) && CanClaim(in view, i))
            {
                floor = (byte)((i + 1) * TowerRules.MilestoneFloors);
                return TowerClick.Claim;
            }
        }

        return TowerClick.None;
    }

    /// <summary>Draws the window on the shared frame (docs/art/hud-ui.md).</summary>
    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        TowerView view = _tower.View;
        RectangleF panel = TowerWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        int rows = this.Fill(in view, in panel);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawRows(in f, in view, in panel, rows, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        for (int i = 0; i < rows; i++)
        {
            _rewards[i].DrawGeometry(in f);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, in view, in panel, rows, pointerDown);
        f.SpriteBatch.End();
        this.DrawCard(in f, rows);
    }

    internal static bool CanClaim(in TowerView view, int index) =>
        view.HighestFloor >= (index + 1) * TowerRules.MilestoneFloors && (view.ClaimedMask & (1 << index)) == 0;

    private static RewardCells[] CreateRewards(IWorldInventoryView inventory, ItemCardFactory cards)
    {
        RewardCells[] rewards = new RewardCells[TowerRules.MilestoneCount];
        for (int i = 0; i < rewards.Length; i++)
        {
            rewards[i] = new RewardCells(inventory, cards);
        }

        return rewards;
    }

    // Puts the milestones' items into their cells and returns how many milestones the server has told.
    private int Fill(in TowerView view, in RectangleF panel)
    {
        if (!view.HasProgress)
        {
            return 0;
        }

        ReadOnlySpan<TowerRewardWire> rewards = view.Rewards.Span;
        int rows = Math.Min(TowerRules.MilestoneCount, rewards.Length);
        for (int i = 0; i < rows; i++)
        {
            RectangleF row = TowerWindowLayout.Row(in panel, i);
            RectangleF line = TowerWindowLayout.Reward(in row);
            _rewards[i].Begin(in line, ItemCellSize.Small);
            _rewards[i].Add(rewards[i].FirstItemId, rewards[i].FirstItemCount);
            _rewards[i].Add(rewards[i].SecondItemId, rewards[i].SecondItemCount);
        }

        return rows;
    }

    private void DrawRows(in HudWindowFrame f, in TowerView view, in RectangleF panel, int rows, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        RectangleF close = TowerWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        for (int i = 0; view.HasProgress && i < TowerRules.MilestoneCount; i++)
        {
            RectangleF start = TowerWindowLayout.Start(in panel, i);
            bool open = TowerRules.CanStartAt(StartFloor(i), view.HighestFloor);
            UiButton.Draw(spriteBatch, skin, in start, UiButtonKind.Secondary, UiButton.Resolve(in start, f.Mouse, pointerDown, open));
        }

        for (int i = 0; i < rows; i++)
        {
            RectangleF row = TowerWindowLayout.Row(in panel, i);
            UiRow.Draw(spriteBatch, skin, in row, f.Mouse is { } point && row.Contains(point));
            _rewards[i].DrawSkin(in f);
            RectangleF claim = TowerWindowLayout.Claim(in row);
            if ((view.ClaimedMask & (1 << i)) != 0)
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Tick, new Vector2(claim.X + 12f, claim.Center.Y), UiPalette.SuccessText);
                continue;
            }

            bool claimable = CanClaim(in view, i);
            UiButton.Draw(
                spriteBatch, skin, in claim, claimable ? UiButtonKind.Primary : UiButtonKind.Secondary, UiButton.Resolve(in claim, f.Mouse, pointerDown, claimable));
        }
    }

    private void DrawText(in HudWindowFrame f, in TowerView view, in RectangleF panel, int rows, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        float x = panel.X + UiMetrics.WindowInset;
        float width = panel.Width - (UiMetrics.WindowInset * 2f);
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("tower.title"), x, panel.Y, width - 40f);
        RectangleF status = TowerWindowLayout.Status(in panel);
        if (!view.HasProgress)
        {
            string waiting = view.Error == TowerError.None ? GameText.Get("tower.loading") : ErrorText(view.Error);
            UiText.DrawCenteredText(spriteBatch, font, waiting, in panel, UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            return;
        }

        string best = _best.Get((view.HighestFloor, version), static k => GameText.Format("tower.best", TextArg.Ungrouped("floor", k.Floor)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, best, new Vector2(x, panel.Y + UiMetrics.WindowContentTop), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("tower.start"), new Vector2(x, panel.Y + 66f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            RectangleF start = TowerWindowLayout.Start(in panel, i);
            string number = _floors[i].Get((StartFloor(i), GameText.Current.Version), static k => NumberText.Ungrouped(k.Floor));
            bool open = TowerRules.CanStartAt(StartFloor(i), view.HighestFloor);
            UiButton.DrawLabel(spriteBatch, font, number, in start, UiButton.Resolve(in start, f.Mouse, pointerDown, open));
        }

        ReadOnlySpan<TowerRewardWire> rewards = view.Rewards.Span;
        for (int i = 0; i < rows; i++)
        {
            RectangleF row = TowerWindowLayout.Row(in panel, i);
            int floor = (i + 1) * TowerRules.MilestoneFloors;
            string title = _titles[i].Get((floor, version), static k => GameText.Format("tower.floor", TextArg.Ungrouped("floor", k.Floor)));
            RectangleF line = TowerWindowLayout.Reward(in row);
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, title, new Vector2(row.X + UiMetrics.CardInset, MathF.Floor(row.Center.Y - (font.LineHeight * UiMetrics.BodyScale * 0.5f))),
                line.X - row.X - UiMetrics.CardInset - UiMetrics.Space2, view.HighestFloor >= floor ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, UiMetrics.BodyScale);
            _rewards[i].DrawText(in f);
            Vector2 money = new(_rewards[i].End + UiMetrics.Space3, row.Center.Y);
            MoneyText.DrawSign(spriteBatch, f.Skin, money, diamond: false);
            MoneyText.DrawText(spriteBatch, f.Skin, font, rewards[i].Gold, money, diamond: false);

            RectangleF claim = TowerWindowLayout.Claim(in row);
            if ((view.ClaimedMask & (1 << i)) != 0)
            {
                UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("tower.claimed"), in claim, claim.Width - 24f, UiPalette.SuccessText, outline, UiMetrics.CaptionScale);
                continue;
            }

            string action = GameText.Get(view.HighestFloor >= floor ? "tower.claim" : "tower.locked");
            UiButton.DrawLabel(spriteBatch, font, action, in claim, UiButton.Resolve(in claim, f.Mouse, pointerDown, CanClaim(in view, i)), UiMetrics.CaptionScale);
        }

        string footer = view.Error == TowerError.None ? GameText.Get("tower.weekly") : ErrorText(view.Error);
        UiText.DrawCenteredText(spriteBatch, font, footer, in status, view.Error == TowerError.None ? UiPalette.TextMuted : UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
    }

    private void DrawCard(in HudWindowFrame f, int rows)
    {
        for (int i = 0; i < rows; i++)
        {
            if (!_rewards[i].DrawCard(in f))
            {
                _rewards[i].HideCard();
            }
        }
    }

    private static string ErrorText(TowerError error) => GameText.Get(error switch
    {
        TowerError.OutOfRange => "tower.error.out_of_range",
        TowerError.Full => "tower.error.full",
        TowerError.FloorLocked => "tower.error.floor_locked",
        TowerError.NotReached => "tower.error.not_reached",
        TowerError.AlreadyClaimed => "tower.error.already_claimed",
        TowerError.InventoryFull => "tower.error.inventory_full",
        TowerError.WalletCapReached => "tower.error.wallet_cap",
        TowerError.BagFrozen => "tower.error.bag_frozen",
        TowerError.Unavailable => "tower.error.unavailable",
        TowerError.InvalidRequest or TowerError.None or _ => "tower.error.invalid",
    });
}
