// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>Draws the guild vault window (ADR-085) in the storage chest's style: frames, icons, then words.</summary>
public static class GuildVaultModalWidget
{
    /// <summary>Draws the window.</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float backdropFade = 1f,
        bool pointerDown = false,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(fonts);
        BitmapFont font = fonts.Ui;
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(view);

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        (float ox, float oy) = GuildVaultLayout.Origin(viewportWidth, viewportHeight);
        view.Labels.Refresh(vault, view.ConfirmDonate, inventory, font, GuildVaultLayout.LogRowRect(ox, oy, 0).Width);

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, inventory, vault, view, bag, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, inventory, vault, view, bag, ox, oy, mouse, time, quality);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, skin, fonts, inventory, vault, view, bag, ox, oy, mouse, pointerDown, viewportWidth, viewportHeight);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF window = new(ox, oy, GuildVaultLayout.PanelW, GuildVaultLayout.PanelH);
        RectangleF close = GuildVaultLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, GuildVaultLayout.LevelCard(ox, oy));
        UiSurface.DrawCard(spriteBatch, skin, GuildVaultLayout.BodyCard(ox, oy, view.ShowLog));

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF rect = GuildVaultLayout.DonateRect(ox, oy, i);
            UiButtonKind kind = view.ConfirmDonate == i ? UiButtonKind.Primary : UiButtonKind.Secondary;
            UiButton.Draw(spriteBatch, skin, in rect, kind, UiButton.Resolve(in rect, mouse, pointerDown, GuildVaultText.DonateAmount(vault, i) > 0L));
        }

        for (int i = 0; i < 2; i++)
        {
            RectangleF rect = GuildVaultLayout.TabRect(ox, oy, i);
            UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Secondary, UiButton.Resolve(in rect, mouse, pointerDown));
            if (view.ShowLog == (i == 1))
            {
                skin.DrawFill(spriteBatch, new RectangleF(rect.X, rect.Bottom - 3f, rect.Width, 3f), UiPalette.Ember);
            }
        }

        if (view.ShowLog)
        {
            return;
        }

        UiSurface.DrawCard(spriteBatch, skin, GuildVaultLayout.BagCard(ox, oy));
        for (int i = 0; i < vault.SlotCount && i < vault.Slots.Length; i++)
        {
            RectangleF rect = GuildVaultLayout.VaultRect(ox, oy, i);
            ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, vault.Slots[i], Hovered(rect, mouse), i == view.DragVaultSlot));
        }

        // Locked rooms stay visible, so the next level's room can be seen.
        for (int i = vault.SlotCount; i < SocialLimits.MaxGuildVaultSlots; i++)
        {
            ItemCell.Draw(spriteBatch, skin, GuildVaultLayout.VaultRect(ox, oy, i), new ItemCellState { Locked = true });
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = GuildVaultLayout.BagRect(ox, oy, i);
            ItemCell.Draw(spriteBatch, skin, in rect, Cell(inventory, bag[i], Hovered(rect, mouse) && !bag[i].IsEmpty, i == view.DragBagSlot));
        }
    }

    private static ItemCellState Cell(IWorldInventoryView inventory, in ItemSlot slot, bool hover = false, bool carried = false) =>
        (carried ? ItemCellState.Carried : ItemCellState.Of(inventory.Items.Rules, in slot)) with { Hover = hover };

    private static ItemSlot Held(GuildVaultContents vault, GuildVaultViewState view, ReadOnlySpan<ItemSlot> bag) =>
        view.DragBagSlot >= 0 && view.DragBagSlot < bag.Length ? bag[view.DragBagSlot]
        : view.DragVaultSlot >= 0 && view.DragVaultSlot < vault.Slots.Length ? vault.Slots[view.DragVaultSlot]
        : ItemSlot.Empty;

    private static void DrawGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse,
        float time,
        GraphicsQuality quality)
    {
        UiWindowFrame.DrawCloseGlyph(batch, new RectangleF(ox, oy, GuildVaultLayout.PanelW, GuildVaultLayout.PanelH));

        RectangleF bar = GuildVaultLayout.ProgressRect(ox, oy);
        // The bar reads like the numbers above it: all the gold given, out of the next level's total.
        float fraction = vault.NextLevelGold == 0L ? 1f : Math.Clamp((float)vault.Donated / vault.NextLevelGold, 0f, 1f);
        batch.FillRectangle(bar, UiPalette.GaugeTrack);
        batch.FillRectangle(new RectangleF(bar.X, bar.Y, MathF.Floor(bar.Width * fraction), bar.Height), UiPalette.GaugeFill);

        if (view.ShowLog)
        {
            return;
        }

        for (int i = 0; i < SocialLimits.MaxGuildVaultSlots; i++)
        {
            ItemCellState state = i >= vault.SlotCount ? new ItemCellState { Locked = true }
                : i < vault.Slots.Length ? Cell(inventory, vault.Slots[i], carried: i == view.DragVaultSlot)
                : ItemCellState.Of(inventory.Items.Rules, ItemSlot.Empty);
            ItemCell.DrawIcon(batch, art, GuildVaultLayout.VaultRect(ox, oy, i), in state, time, quality);
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawIcon(batch, art, GuildVaultLayout.BagRect(ox, oy, i), Cell(inventory, bag[i], carried: i == view.DragBagSlot), time, quality);
        }

        if (mouse.HasValue)
        {
            DragGhost.DrawIcon(batch, art, Cell(inventory, Held(vault, view, bag)), mouse.Value, time, quality);
        }
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown,
        int viewportWidth,
        int viewportHeight)
    {
        BitmapFont font = fonts.Ui;
        ColorRgba black = UiPalette.TextOutline;
        GuildVaultLabels labels = view.Labels;
        RectangleF title = GuildVaultLayout.TitleRect(ox, oy);
        UiWindowFrame.DrawTitle(spriteBatch, font, labels.Title, title.X, oy, title.Width);

        spriteBatch.DrawOutlinedString(font, labels.Progress, new Vector2(ox + 28f, oy + 47f), UiPalette.TextPrimary, black, 1, UiMetrics.BodyScale);
        float leftWidth = font.MeasureString(labels.Withdrawals, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        spriteBatch.DrawOutlinedString(
            font, labels.Withdrawals, new Vector2(ox + GuildVaultLayout.PanelW - 28f - leftWidth, oy + 47f), UiPalette.TextPrimary, black, 1, UiMetrics.BodyScale);

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF rect = GuildVaultLayout.DonateRect(ox, oy, i);
            UiButton.DrawLabel(
                spriteBatch, font, labels.Donate[i], in rect, UiButton.Resolve(in rect, mouse, pointerDown, GuildVaultText.DonateAmount(vault, i) > 0L));
        }

        for (int i = 0; i < 2; i++)
        {
            RectangleF rect = GuildVaultLayout.TabRect(ox, oy, i);
            UiButton.DrawLabel(
                spriteBatch, font, GameText.Get(i == 0 ? "guild_vault.tab.items" : "guild_vault.tab.log"), in rect, UiButton.Resolve(in rect, mouse, pointerDown));
        }

        if (view.ShowLog)
        {
            DrawLog(spriteBatch, font, view, ox, oy);
            if (CutLogLine(view.Labels, view.LogScroll, ox, oy, mouse, out RectangleF row) is { } full)
            {
                TextTip.Draw(spriteBatch, skin, font, full, in row, viewportWidth, viewportHeight);
            }

            return;
        }

        for (int i = 0; i < vault.SlotCount && i < vault.Slots.Length; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, GuildVaultLayout.VaultRect(ox, oy, i), Cell(inventory, vault.Slots[i], carried: i == view.DragVaultSlot));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, GuildVaultLayout.BagRect(ox, oy, i), Cell(inventory, bag[i], carried: i == view.DragBagSlot));
        }

        ItemSlot held = Held(vault, view, bag);
        if (mouse.HasValue && !held.IsEmpty)
        {
            DragGhost.DrawText(spriteBatch, fonts.NumericCaption, held.Quantity, mouse.Value);
        }
    }

    /// <summary>Finds the vault or bag item under <paramref name="mouse"/> on the items tab.</summary>
    internal static bool TryGetHovered(
        Vector2 mouse, GuildVaultContents vault, IWorldInventoryView inventory, int viewportWidth, int viewportHeight,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        bagSlot = -1;
        GuildVaultTarget target = GuildVaultLayout.HitTest(mouse, viewportWidth, viewportHeight, log: false, out int index);
        (float ox, float oy) = GuildVaultLayout.Origin(viewportWidth, viewportHeight);
        item = ItemSlot.Empty;
        anchor = default;
        if (target == GuildVaultTarget.VaultSlot && index < vault.SlotCount && index < vault.Slots.Length)
        {
            item = vault.Slots[index];
            anchor = GuildVaultLayout.VaultRect(ox, oy, index);
        }
        else if (target == GuildVaultTarget.BagSlot)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(bag);
            item = bag[index];
            bagSlot = index;
            anchor = GuildVaultLayout.BagRect(ox, oy, index);
        }

        return !item.IsEmpty;
    }

    /// <summary>Gets the whole text of the log line under the cursor when the row shows it cut.</summary>
    internal static string? CutLogLine(GuildVaultLabels labels, int scroll, float ox, float oy, Vector2? mouse, out RectangleF row)
    {
        for (int i = 0; i < GuildVaultLayout.LogRows && scroll + i < labels.Log.Length; i++)
        {
            row = GuildVaultLayout.LogRowRect(ox, oy, i);
            if (Hovered(row, mouse))
            {
                string full = labels.FullLog[scroll + i];
                return string.Equals(full, labels.Log[scroll + i], StringComparison.Ordinal) ? null : full;
            }
        }

        row = default;
        return null;
    }

    private static void DrawLog(SpriteBatch spriteBatch, BitmapFont font, GuildVaultViewState view, float ox, float oy)
    {
        ReadOnlySpan<string> lines = view.Labels.Log;
        if (lines.Length == 0)
        {
            RectangleF empty = GuildVaultLayout.LogRowRect(ox, oy, 0);
            spriteBatch.DrawOutlinedString(font, GameText.Get("guild_vault.log.empty"), new Vector2(empty.X, empty.Y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
            return;
        }

        for (int row = 0; row < GuildVaultLayout.LogRows && view.LogScroll + row < lines.Length; row++)
        {
            RectangleF rect = GuildVaultLayout.LogRowRect(ox, oy, row);
            spriteBatch.DrawOutlinedString(font, lines[view.LogScroll + row], new Vector2(rect.X, rect.Y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
        }
    }


    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse.HasValue && rect.Contains(mouse.Value);
}
