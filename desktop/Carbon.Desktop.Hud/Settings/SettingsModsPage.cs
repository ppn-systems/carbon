// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Compact Minecraft-style 2-column Mods &amp; Resource Packs page of <see cref="SettingsModalWidget"/> (ADR-071):
/// server-synced packs on the left (read-only) alongside local packs with toggles and priority arrows on the right.
/// </summary>
internal static class SettingsModsPage
{
    internal const int VisibleRows = 7;
    private const float CardTopOffset = 52f;
    private const float CardHeight = 368f;
    private const float ServerCardXOffset = 12f;
    private const float ServerCardWidth = 286f;
    private const float LocalCardXOffset = 308f;
    private const float LocalCardWidth = 340f;
    private const float RowsStartOffset = 42f;
    private const float RowHeight = 38f;
    private const float RowStep = 44f;

    internal static RectangleF GetServerCardRect(float ox, float oy) =>
        new(ox + ServerCardXOffset, oy + CardTopOffset, ServerCardWidth, CardHeight);

    internal static RectangleF GetLocalCardRect(float ox, float oy) =>
        new(ox + LocalCardXOffset, oy + CardTopOffset, LocalCardWidth, CardHeight);

    internal static RectangleF GetLocalToggleRect(float ox, float oy, int visibleSlot)
    {
        RectangleF row = GetLocalRowRect(ox, oy, visibleSlot);
        return new(row.X + 194f, row.Y + 6f, 54f, 26f);
    }

    internal static RectangleF GetLocalUpRect(float ox, float oy, int visibleSlot)
    {
        RectangleF row = GetLocalRowRect(ox, oy, visibleSlot);
        return new(row.X + 254f, row.Y + 6f, 28f, 26f);
    }

    internal static RectangleF GetLocalDownRect(float ox, float oy, int visibleSlot)
    {
        RectangleF row = GetLocalRowRect(ox, oy, visibleSlot);
        return new(row.X + 286f, row.Y + 6f, 28f, 26f);
    }

    internal static SettingsModalAction HandleClick(Vector2 mousePos, SettingsModState modState, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(modState);
        ClampScroll(modState);

        int count = Math.Min(VisibleRows, modState.LocalMods.Count - modState.LocalScroll);
        for (int slot = 0; slot < count; slot++)
        {
            int idx = modState.LocalScroll + slot;
            if (GetLocalToggleRect(ox, oy, slot).Contains(mousePos))
            {
                _ = modState.ToggleLocal(idx);
                ClampScroll(modState);
                return SettingsModalAction.SettingChanged;
            }

            if (modState.LocalMods[idx].IsEnabled)
            {
                if (GetLocalUpRect(ox, oy, slot).Contains(mousePos))
                {
                    _ = modState.MovePriorityUp(idx);
                    return SettingsModalAction.SettingChanged;
                }

                if (GetLocalDownRect(ox, oy, slot).Contains(mousePos))
                {
                    _ = modState.MovePriorityDown(idx);
                    return SettingsModalAction.SettingChanged;
                }
            }
        }

        return SettingsModalAction.None;
    }

    internal static bool HandleScroll(int wheelDelta, Vector2 mousePos, SettingsModState modState, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(modState);
        if (wheelDelta == 0)
        {
            return false;
        }

        int step = Math.Sign(wheelDelta);
        if (GetServerCardRect(ox, oy).Contains(mousePos))
        {
            modState.ServerScroll = Math.Clamp(modState.ServerScroll + step, 0, MaxScroll(modState.ServerMods.Count));
            return true;
        }

        if (GetLocalCardRect(ox, oy).Contains(mousePos))
        {
            modState.LocalScroll = Math.Clamp(modState.LocalScroll + step, 0, MaxScroll(modState.LocalMods.Count));
            return true;
        }

        return false;
    }

    internal static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        SettingsModState modState,
        float ox,
        float oy,
        Vector2? mouseScreenPos)
    {
        ClampScroll(modState);
        RectangleF serverCard = GetServerCardRect(ox, oy);
        RectangleF localCard = GetLocalCardRect(ox, oy);
        skin.DrawCard(spriteBatch, in serverCard, UiPalette.BorderSubtle, bodyAlpha: 215);
        skin.DrawCard(spriteBatch, in localCard, UiPalette.BorderSubtle, bodyAlpha: 215);

        int serverCount = Math.Min(VisibleRows, modState.ServerMods.Count - modState.ServerScroll);
        for (int slot = 0; slot < serverCount; slot++)
        {
            RectangleF row = GetServerRowRect(ox, oy, slot);
            skin.DrawInset(spriteBatch, in row, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }

        int localCount = Math.Min(VisibleRows, modState.LocalMods.Count - modState.LocalScroll);
        for (int slot = 0; slot < localCount; slot++)
        {
            int idx = modState.LocalScroll + slot;
            LocalModListItem item = modState.LocalMods[idx];
            RectangleF row = GetLocalRowRect(ox, oy, slot);
            skin.DrawInset(
                spriteBatch,
                in row,
                item.IsEnabled ? UiPalette.CardFill : UiPalette.SlotFill,
                item.IsEnabled ? UiPalette.BorderSubtle : UiPalette.BorderOuter);

            RectangleF toggleRect = GetLocalToggleRect(ox, oy, slot);
            bool hoverToggle = mouseScreenPos.HasValue && toggleRect.Contains(mouseScreenPos.Value);
            SettingsOptionLabels.DrawToggleButton(spriteBatch, skin, in toggleRect, item.IsEnabled, hoverToggle);

            if (item.IsEnabled)
            {
                RectangleF upRect = GetLocalUpRect(ox, oy, slot);
                RectangleF downRect = GetLocalDownRect(ox, oy, slot);
                bool hoverUp = mouseScreenPos.HasValue && upRect.Contains(mouseScreenPos.Value);
                bool hoverDown = mouseScreenPos.HasValue && downRect.Contains(mouseScreenPos.Value);
                skin.DrawButton(spriteBatch, in upRect, hoverUp ? UiPalette.SlotHoverFill : UiPalette.SlotFill, hoverUp ? UiPalette.BorderActive : UiPalette.BorderOuter);
                skin.DrawButton(spriteBatch, in downRect, hoverDown ? UiPalette.SlotHoverFill : UiPalette.SlotFill, hoverDown ? UiPalette.BorderActive : UiPalette.BorderOuter);
            }
        }
    }

    internal static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        SettingsModState modState,
        float ox,
        float oy,
        ColorRgba outline)
    {
        ClampScroll(modState);
        RectangleF serverCard = GetServerCardRect(ox, oy);
        RectangleF localCard = GetLocalCardRect(ox, oy);

        spriteBatch.DrawOutlinedString(
            font,
            GameText.Get("settings.mods_server_header"),
            new Vector2(serverCard.X + 12f, serverCard.Y + 10f),
            UiPalette.TextWarm,
            outline,
            1,
            1f);

        spriteBatch.DrawOutlinedString(
            font,
            GameText.Get("settings.mods_local_header"),
            new Vector2(localCard.X + 12f, localCard.Y + 10f),
            UiPalette.TextWarm,
            outline,
            1,
            1f);

        Span<char> scratch = stackalloc char[256];
        string syncedBadge = GameText.Get("settings.mods_synced_badge");
        if (modState.ServerMods.Count == 0)
        {
            string emptyKey = modState.IsConnectedToServer ? "settings.mods_server_none" : "settings.mods_not_connected";
            RectangleF emptyBand = new(serverCard.X + 14f, serverCard.Y + 56f, serverCard.Width - 28f, 44f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get(emptyKey),
                in emptyBand,
                emptyBand.Width,
                UiPalette.TextMuted,
                outline,
                0.92f);
        }
        else
        {
            int serverCount = Math.Min(VisibleRows, modState.ServerMods.Count - modState.ServerScroll);
            for (int slot = 0; slot < serverCount; slot++)
            {
                ServerModSummary serverMod = modState.ServerMods[modState.ServerScroll + slot];
                RectangleF row = GetServerRowRect(ox, oy, slot);
                string label = $"{serverMod.Name} v{serverMod.Version}";
                ReadOnlySpan<char> text = NineSliceUiSkin.TruncateToWidth(font, label.AsSpan(), row.Width - 86f, scratch, out TextMeasureOutcome measure, 0.90f);
                spriteBatch.DrawOutlinedString(
                    font,
                    text,
                    new Vector2(row.X + 8f, row.Y + MathF.Floor((row.Height - measure.Height) * 0.5f)),
                    UiPalette.TextPrimary,
                    outline,
                    1,
                    0.90f);

                RectangleF badgeRect = new(row.Right - 72f, row.Y, 66f, row.Height);
                NineSliceUiSkin.DrawCenteredTruncatedText(
                    spriteBatch,
                    font,
                    syncedBadge,
                    in badgeRect,
                    badgeRect.Width,
                    UiPalette.TextMuted,
                    outline,
                    0.80f);
            }
        }

        ReadOnlySpan<char> hintText = NineSliceUiSkin.TruncateToWidth(
            font,
            GameText.Get("settings.mods_priority_hint").AsSpan(),
            localCard.Width - 24f,
            scratch,
            out _,
            0.80f);
        spriteBatch.DrawOutlinedString(
            font,
            hintText,
            new Vector2(localCard.X + 12f, localCard.Bottom - 20f),
            UiPalette.TextMuted,
            outline,
            1,
            0.80f);

        if (modState.LocalMods.Count == 0)
        {
            RectangleF emptyBand = new(localCard.X + 14f, localCard.Y + 56f, localCard.Width - 28f, 44f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get("settings.mods_local_none"),
                in emptyBand,
                emptyBand.Width,
                UiPalette.TextMuted,
                outline,
                0.92f);
            return;
        }

        int localCount = Math.Min(VisibleRows, modState.LocalMods.Count - modState.LocalScroll);
        for (int slot = 0; slot < localCount; slot++)
        {
            int idx = modState.LocalScroll + slot;
            LocalModListItem item = modState.LocalMods[idx];
            RectangleF row = GetLocalRowRect(ox, oy, slot);
            string label = $"{item.Name} v{item.Version}";
            ReadOnlySpan<char> nameText = NineSliceUiSkin.TruncateToWidth(font, label.AsSpan(), 180f, scratch, out TextMeasureOutcome measure, 0.90f);
            spriteBatch.DrawOutlinedString(
                font,
                nameText,
                new Vector2(row.X + 8f, row.Y + MathF.Floor((row.Height - measure.Height) * 0.5f)),
                item.IsEnabled ? UiPalette.TextPrimary : UiPalette.TextMuted,
                outline,
                1,
                0.90f);

            RectangleF toggleRect = GetLocalToggleRect(ox, oy, slot);
            string toggleText = SettingsOptionLabels.ToggleOnOffText(item.IsEnabled);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                toggleText,
                in toggleRect,
                item.IsEnabled ? UiPalette.TextPrimary : UiPalette.TextMuted,
                outline,
                0.85f);

            if (item.IsEnabled)
            {
                RectangleF upRect = GetLocalUpRect(ox, oy, slot);
                RectangleF downRect = GetLocalDownRect(ox, oy, slot);
                bool canUp = idx > 0 && modState.LocalMods[idx - 1].IsEnabled;
                bool canDown = idx + 1 < modState.LocalMods.Count && modState.LocalMods[idx + 1].IsEnabled;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", in upRect, canUp ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, 0.90f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", in downRect, canDown ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, 0.90f);
            }
        }
    }

    private static RectangleF GetServerRowRect(float ox, float oy, int visibleSlot)
    {
        RectangleF card = GetServerCardRect(ox, oy);
        return new(card.X + 10f, card.Y + RowsStartOffset + (visibleSlot * RowStep), ServerCardWidth - 20f, RowHeight);
    }

    private static RectangleF GetLocalRowRect(float ox, float oy, int visibleSlot)
    {
        RectangleF card = GetLocalCardRect(ox, oy);
        return new(card.X + 10f, card.Y + RowsStartOffset + (visibleSlot * RowStep), LocalCardWidth - 20f, RowHeight);
    }

    private static void ClampScroll(SettingsModState modState)
    {
        modState.ServerScroll = Math.Clamp(modState.ServerScroll, 0, MaxScroll(modState.ServerMods.Count));
        modState.LocalScroll = Math.Clamp(modState.LocalScroll, 0, MaxScroll(modState.LocalMods.Count));
    }

    private static int MaxScroll(int totalCount) => Math.Max(0, totalCount - VisibleRows);
}
