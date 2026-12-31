// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>
/// Where everything of the guild vault window is (ADR-085), shared by drawing, clicking and focus: the level card with its
/// donate buttons, a card with the tabs Rooms and Log, and the bag.
/// </summary>
internal readonly record struct GuildVaultLayout(Vector2 Origin)
{
    public const float Width = 412f;
    public const float Height = 674f;

    /// <summary>Donate buttons: two fixed amounts, then what the next level still needs.</summary>
    public const int DonateButtons = 3;

    /// <summary>Log lines shown at once.</summary>
    public const int LogRows = 13;

    public const int Tabs = 2;

    private const float CardWidth = Width - (2f * UiMetrics.WindowInset);
    private const float InnerWidth = CardWidth - (2f * UiMetrics.CardInset);
    private const float LevelHeight = 90f;
    private const float BodyHeight = 296f;
    private const float AmountWidth = 96f;
    private const float ButtonGap = 8f;
    // The next level's button holds the longest label.
    private const float RestWidth = InnerWidth - (2f * (AmountWidth + ButtonGap));
    private const float ButtonHeight = 26f;
    private const float LogPitch = 18f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Level => new(this.Origin.X + UiMetrics.WindowInset, this.Origin.Y + UiMetrics.WindowContentTop, CardWidth, LevelHeight);

    public RectangleF Progress => new(this.Level.X + UiMetrics.CardInset, this.Level.Y + 8f, InnerWidth, 16f);

    public RectangleF Gauge => new(this.Progress.X, this.Level.Y + 30f, InnerWidth, UiGauge.Thick);

    public RectangleF Body => new(this.Level.X, this.Level.Bottom + UiMetrics.WindowCardGap, CardWidth, BodyHeight);

    public RectangleF TabBar => new(this.Body.X + UiMetrics.CardInset, this.Body.Y + 6f, InnerWidth, UiTabStrip.Height);

    public CellGrid Rooms => new(new Vector2(this.TabBar.X, this.TabBar.Bottom + UiMetrics.Space3 + 2f), ItemCellSize.Small, SocialLimits.MaxGuildVaultSlots);

    public BagPane Bag => new(new Vector2(this.Body.X, this.Body.Bottom + UiMetrics.WindowCardGap), ItemCellSize.Small);

    public RectangleF LogTrack => new(this.TabBar.Right - UiScrollBar.Width, this.TabBar.Bottom + UiMetrics.Space2, UiScrollBar.Width, LogRows * LogPitch);

    /// <summary>Gets donate button <paramref name="index"/>.</summary>
    public RectangleF Donate(int index) => new(
        this.Progress.X + (index * (AmountWidth + ButtonGap)), this.Level.Bottom - UiMetrics.CardInset - ButtonHeight,
        index == DonateButtons - 1 ? RestWidth : AmountWidth, ButtonHeight);

    /// <summary>Gets the button that sends the donation asked about, across the first two places.</summary>
    public RectangleF Confirm => this.Donate(0) with { Width = (2f * AmountWidth) + ButtonGap };

    public RectangleF Cancel => this.Donate(2);

    public RectangleF Tab(int index)
    {
        RectangleF bar = this.TabBar;
        return UiTabStrip.TabRect(in bar, index, Tabs);
    }

    public RectangleF LogRow(int row) => new(this.TabBar.X, this.LogTrack.Y + (row * LogPitch), InnerWidth - UiScrollBar.HitWidth, LogPitch);

    public static GuildVaultLayout For(int viewportWidth, int viewportHeight) => new(
        new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Max(0f, MathF.Floor((viewportHeight - Height) * 0.5f))));

    /// <summary>
    /// Finds what is under <paramref name="point"/>; <paramref name="index"/> is the slot, button or tab. While a
    /// donation is asked about (<paramref name="confirming"/>, its button, or -1), only Confirm and Cancel stand there.
    /// </summary>
    public GuildVaultTarget HitTest(Vector2 point, bool log, int confirming, out int index)
    {
        index = -1;
        if (this.Close.Contains(point))
        {
            return GuildVaultTarget.Close;
        }

        if (confirming >= 0)
        {
            if (this.Confirm.Contains(point))
            {
                index = confirming;
                return GuildVaultTarget.Donate;
            }

            if (this.Cancel.Contains(point))
            {
                return GuildVaultTarget.Cancel;
            }
        }
        else
        {
            for (int i = 0; i < DonateButtons; i++)
            {
                if (this.Donate(i).Contains(point))
                {
                    index = i;
                    return GuildVaultTarget.Donate;
                }
            }
        }

        for (int i = 0; i < Tabs; i++)
        {
            if (this.Tab(i).Contains(point))
            {
                index = i;
                return GuildVaultTarget.Tab;
            }
        }

        if (!log && this.Rooms.TryHit(point, out index))
        {
            return GuildVaultTarget.VaultSlot;
        }

        return this.Bag.TryHit(point, out index) ? GuildVaultTarget.BagSlot : GuildVaultTarget.None;
    }
}
