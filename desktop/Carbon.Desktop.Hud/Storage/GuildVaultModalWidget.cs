// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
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
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float backdropFade = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(view);

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        (float ox, float oy) = GuildVaultLayout.Origin(viewportWidth, viewportHeight);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(138, backdropFade)));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, vault, view, bag, ox, oy, mouse);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, vault, view, bag, ox, oy, mouse);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, skin, font, inventory, vault, view, bag, ox, oy, mouse);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse)
    {
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, GuildVaultLayout.PanelW, GuildVaultLayout.PanelH), UiPalette.BorderOuter, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, GuildVaultLayout.LevelCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, GuildVaultLayout.BodyCard(ox, oy, view.ShowLog), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = GuildVaultLayout.CloseRect(ox, oy);
        skin.DrawButton(spriteBatch, in close, Hovered(close, mouse) ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF rect = GuildVaultLayout.DonateRect(ox, oy, i);
            bool enabled = GuildVaultText.DonateAmount(vault, i) > 0L;
            ColorRgba fill = view.ConfirmDonate == i ? UiPalette.SlotSelectedFill : enabled && Hovered(rect, mouse) ? UiPalette.SlotHoverFill : UiPalette.SlotFill;
            skin.DrawButton(spriteBatch, in rect, fill, view.ConfirmDonate == i ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        for (int i = 0; i < 2; i++)
        {
            RectangleF rect = GuildVaultLayout.TabRect(ox, oy, i);
            bool active = view.ShowLog == (i == 1);
            ColorRgba fill = active ? UiPalette.SlotSelectedFill : Hovered(rect, mouse) ? UiPalette.SlotHoverFill : UiPalette.SlotFill;
            skin.DrawButton(spriteBatch, in rect, fill, active ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        if (view.ShowLog)
        {
            return;
        }

        skin.DrawCard(spriteBatch, GuildVaultLayout.BagCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);
        for (int i = 0; i < vault.SlotCount && i < vault.Slots.Length; i++)
        {
            RectangleF rect = GuildVaultLayout.VaultRect(ox, oy, i);
            DrawSlot(spriteBatch, skin, rect, i == view.DragVaultSlot, Hovered(rect, mouse));
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = GuildVaultLayout.BagRect(ox, oy, i);
            DrawSlot(spriteBatch, skin, rect, i == view.DragBagSlot, Hovered(rect, mouse) && !bag[i].IsEmpty);
        }
    }

    private static void DrawSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, bool dragged, bool hover) =>
        skin.DrawSlot(
            spriteBatch,
            in rect,
            dragged ? UiPalette.SlotSelectedFill : hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill,
            dragged || hover ? UiPalette.BorderActive : UiPalette.BorderSubtle);

    private static void DrawGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse)
    {
        UiGlyphs.DrawClose(batch, GuildVaultLayout.CloseRect(ox, oy), UiPalette.TextPrimary);

        RectangleF bar = GuildVaultLayout.ProgressRect(ox, oy);
        // The bar reads like the numbers above it: all the gold given, out of the next level's total.
        float fraction = vault.NextLevelGold == 0L ? 1f : Math.Clamp((float)vault.Donated / vault.NextLevelGold, 0f, 1f);
        batch.FillRectangle(bar, UiPalette.SlotFill);
        batch.FillRectangle(new RectangleF(bar.X, bar.Y, MathF.Floor(bar.Width * fraction), bar.Height), UiPalette.ConfirmBorder);

        if (view.ShowLog)
        {
            return;
        }

        // Locked slots stay visible as empty outlines, so the next level's room can be seen.
        for (int i = vault.SlotCount; i < SocialLimits.MaxGuildVaultSlots; i++)
        {
            batch.FillRectangle(GuildVaultLayout.VaultRect(ox, oy, i), new ColorRgba(0, 0, 0, 70));
        }

        for (int i = 0; i < vault.SlotCount && i < vault.Slots.Length; i++)
        {
            if (i != view.DragVaultSlot && !vault.Slots[i].IsEmpty)
            {
                DrawItem(batch, art, GuildVaultLayout.VaultRect(ox, oy, i), vault.Slots[i].ItemId);
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != view.DragBagSlot && !bag[i].IsEmpty)
            {
                DrawItem(batch, art, GuildVaultLayout.BagRect(ox, oy, i), bag[i].ItemId);
            }
        }

        uint dragged = view.DragBagSlot >= 0 && view.DragBagSlot < bag.Length ? bag[view.DragBagSlot].ItemId
            : view.DragVaultSlot >= 0 && view.DragVaultSlot < vault.Slots.Length ? vault.Slots[view.DragVaultSlot].ItemId
            : 0u;
        if (dragged != 0u && mouse.HasValue && art is not null && art.TryGetItem(dragged, out CompiledItemVectorArt? icon))
        {
            VectorRigRenderer.DrawItemIcon(batch, icon, mouse.Value, 30f, alpha: 220);
        }
    }

    private static void DrawItem(GeometryBatch batch, IVectorArtLibrary? art, RectangleF slot, uint itemId)
    {
        if (art is null || !art.TryGetItem(itemId, out CompiledItemVectorArt? icon))
        {
            return;
        }

        Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        ItemTierBackdrop.Draw(batch, icon, center, slot.Width);
        VectorRigRenderer.DrawItemIcon(batch, icon, center, 26f);
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        ReadOnlySpan<ItemSlot> bag,
        float ox,
        float oy,
        Vector2? mouse)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF title = GuildVaultLayout.TitleRect(ox, oy);
        string heading = GameText.Format("guild_vault.title", new TextArg("level", vault.Level.ToString(CultureInfo.InvariantCulture)));
        spriteBatch.DrawOutlinedString(font, heading, new Vector2(title.X, title.Y), UiPalette.TextWarm, black, 1, 1.0f);

        spriteBatch.DrawOutlinedString(font, GuildVaultText.Progress(vault), new Vector2(ox + 28f, oy + 47f), UiPalette.TextPrimary, black, 1, 1f);
        string left = GuildVaultText.Withdrawals(vault.WithdrawalsLeft);
        float leftWidth = font.MeasureString(left, TextLayoutOptions.Default).Width;
        spriteBatch.DrawOutlinedString(font, left, new Vector2(ox + GuildVaultLayout.PanelW - 28f - leftWidth, oy + 47f), UiPalette.TextPrimary, black, 1, 1f);

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF rect = GuildVaultLayout.DonateRect(ox, oy, i);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GuildVaultText.DonateLabel(vault, i, view.ConfirmDonate == i), in rect, UiPalette.TextPrimary, black);
        }

        for (int i = 0; i < 2; i++)
        {
            RectangleF rect = GuildVaultLayout.TabRect(ox, oy, i);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch, font, GameText.Get(i == 0 ? "guild_vault.tab.items" : "guild_vault.tab.log"), in rect, UiPalette.TextPrimary, black);
        }

        if (view.ShowLog)
        {
            DrawLog(spriteBatch, font, inventory, vault, view, ox, oy);
            return;
        }

        string? hovered = null;
        RectangleF hoveredSlot = default;
        for (int i = 0; i < vault.SlotCount && i < vault.Slots.Length; i++)
        {
            RectangleF rect = GuildVaultLayout.VaultRect(ox, oy, i);
            ItemSlot item = vault.Slots[i];
            if (item.IsEmpty || i == view.DragVaultSlot)
            {
                continue;
            }

            DrawCount(spriteBatch, font, item.Quantity, rect);
            if (Hovered(rect, mouse))
            {
                hovered = inventory.Items.GetDisplayName(item.ItemId);
                hoveredSlot = rect;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = GuildVaultLayout.BagRect(ox, oy, i);
            if (bag[i].IsEmpty || i == view.DragBagSlot)
            {
                continue;
            }

            DrawCount(spriteBatch, font, bag[i].Quantity, rect);
            if (Hovered(rect, mouse))
            {
                hovered = inventory.Items.GetDisplayName(bag[i].ItemId);
                hoveredSlot = rect;
            }
        }

        if (hovered is not null && view.DragBagSlot < 0 && view.DragVaultSlot < 0)
        {
            TextMeasureOutcome size = font.MeasureString(hovered, TextLayoutOptions.Default);
            RectangleF card = new(
                MathF.Floor(hoveredSlot.X + ((hoveredSlot.Width - size.Width - 16f) * 0.5f)),
                hoveredSlot.Y - size.Height - 14f,
                MathF.Ceiling(size.Width) + 16f,
                MathF.Ceiling(size.Height) + 10f);
            skin.DrawCard(spriteBatch, card, UiPalette.BorderOuter, bodyAlpha: 250);
            spriteBatch.DrawOutlinedString(font, hovered, new Vector2(card.X + 8f, card.Y + 5f), UiPalette.TextWarm, black, 1, 1f);
        }
    }

    private static void DrawLog(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        GuildVaultContents vault,
        GuildVaultViewState view,
        float ox,
        float oy)
    {
        if (vault.Log.Count == 0)
        {
            RectangleF empty = GuildVaultLayout.LogRowRect(ox, oy, 0);
            spriteBatch.DrawOutlinedString(font, GameText.Get("guild_vault.log.empty"), new Vector2(empty.X, empty.Y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);
            return;
        }

        for (int row = 0; row < GuildVaultLayout.LogRows && view.LogScroll + row < vault.Log.Count; row++)
        {
            GuildVaultLine line = vault.Log[view.LogScroll + row];
            RectangleF rect = GuildVaultLayout.LogRowRect(ox, oy, row);
            string name = line.ItemId == 0u ? string.Empty : inventory.Items.GetDisplayName(line.ItemId);
            string text = NineSliceUiSkin.TruncateToWidth(font, GuildVaultText.LogLine(in line, name), rect.Width, 1f);
            spriteBatch.DrawOutlinedString(font, text, new Vector2(rect.X, rect.Y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);
        }
    }

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, int count, RectangleF slot)
    {
        if (count <= 1)
        {
            return;
        }

        Span<char> buffer = stackalloc char[16];
        if (!count.TryFormat(buffer, out int length, provider: CultureInfo.InvariantCulture))
        {
            return;
        }

        ReadOnlySpan<char> text = buffer[..length];
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(
            font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);
    }

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse.HasValue && rect.Contains(mouse.Value);
}
