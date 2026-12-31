// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Vault;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>The card with the tabs: every room of the vault, also a locked one, or the log of what was moved.</summary>
internal sealed class GuildVaultRoomsCard
{
    private readonly UiTabStrip _tabs = new();
    private readonly ItemCellState[] _cells = new ItemCellState[SocialLimits.MaxGuildVaultSlots];
    private readonly CachedLabel<(int Level, int Version)> _opens = new();

    public void Read(ItemRules rules, GuildVaultContents vault, GuildVaultViewState view, in GuildVaultLayout layout, Vector2? mouse)
    {
        for (int i = 0; i < _cells.Length; i++)
        {
            if (i >= vault.SlotCount)
            {
                _cells[i] = new ItemCellState { Locked = true };
                continue;
            }

            ItemSlot slot = i < vault.Slots.Length ? vault.Slots[i] : ItemSlot.Empty;
            _cells[i] = i == view.DragVaultSlot
                ? ItemCellState.Carried
                : ItemCellState.Of(rules, in slot) with { Hover = mouse is { } point && layout.Rooms.SlotRect(i).Contains(point) };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultViewState view)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Body);
        RectangleF bar = layout.TabBar;
        _tabs.Draw(f.SpriteBatch, f.Skin, in bar, GuildVaultLayout.Tabs, view.ShowLog ? 1 : 0, f.AnimTime, f.ReduceMotion);
        if (view.ShowLog)
        {
            view.LogBar.Draw(f.SpriteBatch, f.Skin, layout.LogTrack, view.LogRange, f.Mouse);
        }
        else
        {
            layout.Rooms.Draw(f.SpriteBatch, f.Skin, _cells);
        }
    }

    public void DrawIcons(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultViewState view)
    {
        if (!view.ShowLog)
        {
            layout.Rooms.DrawIcons(f.Geometry, f.Art, _cells, f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultContents vault, GuildVaultViewState view)
    {
        RectangleF bar = layout.TabBar;
        UiTabStrip.DrawText(f.SpriteBatch, f.Font, GameText.Get("guild_vault.tab.items"), in bar, 0, GuildVaultLayout.Tabs, !view.ShowLog);
        UiTabStrip.DrawText(f.SpriteBatch, f.Font, GameText.Get("guild_vault.tab.log"), in bar, 1, GuildVaultLayout.Tabs, view.ShowLog);
        if (view.ShowLog)
        {
            DrawLog(in f, in layout, view);
            return;
        }

        layout.Rooms.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _cells);
        if (f.Mouse is { } mouse && layout.Rooms.TryHit(mouse, out int room) && room >= vault.SlotCount)
        {
            string opens = _opens.Get(
                (GuildVaultRules.OpeningLevel(room), GameText.Current.Version),
                static k => GameText.Format("guild_vault.locked", new TextArg("level", k.Level)));
            TextTip.Draw(f.SpriteBatch, f.Skin, f.Font, opens, layout.Rooms.SlotRect(room), f.ViewportWidth, f.ViewportHeight);
        }
    }

    /// <summary>Gets the whole text of the log line under the pointer when the row shows it cut.</summary>
    public static string? CutLine(GuildVaultViewState view, in GuildVaultLayout layout, Vector2? mouse, out RectangleF row)
    {
        ArgumentNullException.ThrowIfNull(view);
        GuildVaultLabels labels = view.Labels;
        for (int i = 0; i < GuildVaultLayout.LogRows && view.LogScroll + i < labels.Log.Length; i++)
        {
            row = layout.LogRow(i);
            if (mouse is { } point && row.Contains(point))
            {
                string full = labels.FullLog[view.LogScroll + i];
                return string.Equals(full, labels.Log[view.LogScroll + i], StringComparison.Ordinal) ? null : full;
            }
        }

        row = default;
        return null;
    }

    private static void DrawLog(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultViewState view)
    {
        ReadOnlySpan<string> lines = view.Labels.Log;
        if (lines.IsEmpty)
        {
            RectangleF empty = layout.LogRow(0);
            Line(in f, GameText.Get("guild_vault.log.empty"), in empty, UiPalette.TextMuted);
            return;
        }

        for (int i = 0; i < GuildVaultLayout.LogRows && view.LogScroll + i < lines.Length; i++)
        {
            RectangleF row = layout.LogRow(i);
            Line(in f, lines[view.LogScroll + i], in row, UiPalette.TextPrimary);
        }

        if (CutLine(view, in layout, f.Mouse, out RectangleF cut) is { } full)
        {
            TextTip.Draw(f.SpriteBatch, f.Skin, f.Font, full, in cut, f.ViewportWidth, f.ViewportHeight);
        }
    }

    private static void Line(in HudWindowFrame f, string text, in RectangleF row, ColorRgba color) =>
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, text, new Vector2(row.X, row.Y), row.Width, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
}
