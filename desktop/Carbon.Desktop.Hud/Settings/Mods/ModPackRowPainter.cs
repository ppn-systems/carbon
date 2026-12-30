// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// Draws the rows of a mod picker over the shared row: the pack's emblem or icon, its name, version and description, its
/// badges and its warning, and the lock of a pack the player cannot move.
/// </summary>
internal sealed class ModPackRowPainter(ModPackRowStyle style)
{
    private const float RowGap = 4f;
    private const float WarnWidth = 1.5f;

    private static readonly ColorRgba s_artPillFill = new(24, 72, 56, 225);
    private static readonly ColorRgba s_artPillBorder = new(82, 168, 128, 225);
    private static readonly ColorRgba s_cfgPillFill = new(78, 56, 24, 225);
    private static readonly ColorRgba s_cfgPillBorder = new(184, 140, 68, 225);
    private static readonly ColorRgba s_scrPillFill = new(58, 38, 86, 225);
    private static readonly ColorRgba s_scrPillBorder = new(152, 114, 212, 225);
    private static readonly ColorRgba s_serverPillFill = new(18, 66, 76, 232);
    private static readonly ColorRgba s_serverPillBorder = new(78, 178, 186, 232);
    private static readonly ColorRgba s_basePillFill = new(60, 50, 28, 232);
    private static readonly ColorRgba s_basePillBorder = new(178, 146, 76, 232);
    private static readonly ColorRgba s_warnBorder = new(214, 142, 56, 235);
    private static readonly ColorRgba s_warnPillFill = new(92, 52, 20, 235);
    private static readonly ColorRgba s_warnPillBorder = new(226, 152, 62, 235);
    private static readonly ColorRgba s_warnTextColor = new(250, 198, 108, 255);

    /// <summary>Gets where the rows of the column framed by <paramref name="column"/> are.</summary>
    public UiRowList Rows(in RectangleF column, ScrollRange range)
    {
        float pitch = style.Height + RowGap;
        RectangleF bounds = new(column.X + style.Left, column.Y + style.Top, column.Width - style.WidthTrim, (ModPackList.VisibleRows * pitch) - RowGap);
        return new UiRowList(bounds, style.Height, pitch, range);
    }

    /// <summary>Gets where the emblem of <paramref name="row"/> is, which is also where its arrows are.</summary>
    public RectangleF Emblem(in RectangleF row) =>
        new(row.X + style.EmblemInset, row.Y + ((row.Height - style.EmblemSize) * 0.5f), style.EmblemSize, style.EmblemSize);

    /// <summary>Draws the row and its warning frame in a skin pass.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, ModPackRow pack, bool hover, bool chosen)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(pack);
        UiRow.Draw(spriteBatch, skin, in row, hover && !pack.IsLocked, chosen);
        if (pack.IsWarning)
        {
            skin.DrawRing(spriteBatch, in row, WarnWidth, s_warnBorder);
        }
    }

    /// <summary>Draws the pack's own icon, after the skin of every row so the atlas is bound once.</summary>
    public void DrawIcon(SpriteBatch spriteBatch, in RectangleF row, ModPackRow pack, ModPackIconCache? icons, IGraphicsDevice? device)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(pack);
        if (icons?.GetOrLoad(device, pack.IconPath) is Texture2D texture)
        {
            RectangleF emblem = this.Emblem(in row);
            RectangleF inner = new(emblem.X + 2f, emblem.Y + 2f, emblem.Width - 4f, emblem.Height - 4f);
            spriteBatch.Draw(texture, in inner);
        }
    }

    /// <summary>
    /// Draws the emblem, the arrows of a row the pointer or the cursor is on, the lock and the badges.
    /// </summary>
    public void DrawGeometry(
        GeometryBatch geometry,
        BitmapFont font,
        in RectangleF row,
        ModPackRow pack,
        ModPackList packs,
        Vector2 pointer,
        bool current,
        ModPackIconCache? icons,
        IGraphicsDevice? device)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(packs);

        bool active = !pack.IsLocked && (current || row.Contains(pointer));
        RectangleF emblem = this.Emblem(in row);
        if (icons?.GetOrLoad(device, pack.IconPath) is not null)
        {
            ModPackEmblemRenderer.DrawEmblemFrame(geometry, in emblem, active);
        }
        else
        {
            ModPackEmblemRenderer.DrawEmblem(geometry, in emblem, pack.Id, pack.Kind, active);
        }

        if (active && !pack.IsChosen)
        {
            ModPackEmblemRenderer.DrawAvailableOverlay(geometry, in emblem, emblem.Contains(pointer));
        }
        else if (active)
        {
            bool canUp = packs.CanMoveUp(pack.Id);
            bool canDown = packs.CanMoveDown(pack.Id);
            SelectedEmblemAction hovered = ModPackEmblemRenderer.HitTestSelectedEmblem(in emblem, pointer, canUp, canDown);
            ModPackEmblemRenderer.DrawSelectedOverlay(geometry, in emblem, canUp, canDown, hovered);
        }

        if (pack.IsLocked)
        {
            RectangleF locked = new(row.Right - style.LockRight, row.Y + style.LockY, style.LockSize, style.LockSize);
            ModPackEmblemRenderer.DrawLockIcon(geometry, in locked, UiPalette.TextMuted);
            RectangleF source = this.SourcePill(font, in row, pack);
            bool server = pack.Kind == ModPackEmblemKind.ServerSynced;
            ModPackEmblemRenderer.DrawPill(geometry, in source, server ? s_serverPillFill : s_basePillFill, server ? s_serverPillBorder : s_basePillBorder);
            return;
        }

        float cursor = row.Right - style.EdgeInset;
        if (pack.HasScripts)
        {
            this.DrawPill(geometry, font, in row, GameText.Get("settings.mods_badge_scripts"), ref cursor, s_scrPillFill, s_scrPillBorder);
        }

        if (pack.HasConfig)
        {
            this.DrawPill(geometry, font, in row, GameText.Get("settings.mods_badge_config"), ref cursor, s_cfgPillFill, s_cfgPillBorder);
        }

        if (pack.HasAssets)
        {
            this.DrawPill(geometry, font, in row, GameText.Get("settings.mods_badge_assets"), ref cursor, s_artPillFill, s_artPillBorder);
        }

        if (pack.WarnBadge is { } warning)
        {
            this.DrawPill(geometry, font, in row, warning, ref cursor, s_warnPillFill, s_warnPillBorder);
        }
    }

    /// <summary>Draws the name, the version, the description and the words on the badges.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF row, ModPackRow pack)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(pack);

        ColorRgba black = UiPalette.TextOutline;
        float textX = row.X + style.EmblemSize + style.TextGap;
        float rightEdge = row.Right - (pack.IsLocked ? style.LockedEdgeInset : style.EdgeInset);
        float versionWidth = pack.VersionText.Length == 0 ? 0f : Measure(font, pack.VersionText, style.VersionScale);
        float nameRoom = MathF.Max(style.MinTextWidth, rightEdge - textX - (versionWidth > 0f ? versionWidth + style.VersionRoom : 0f));
        ColorRgba title = pack.IsLocked ? UiPalette.TextWarm : UiPalette.TextPrimary;
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, pack.Name, new Vector2(textX, row.Y + style.NameY), nameRoom, title, black, style.NameScale);

        if (versionWidth > 0f)
        {
            float nameWidth = MathF.Min(nameRoom, Measure(font, pack.Name, style.NameScale));
            Vector2 at = new(textX + nameWidth + style.VersionGap, row.Y + style.VersionY);
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, pack.VersionText, at, versionWidth + 4f, UiPalette.TextMuted, black, style.VersionScale);
        }

        float descriptionRoom = MathF.Max(style.MinTextWidth, row.Right - style.EdgeInset - this.BadgesWidth(font, pack) - style.DescriptionGap - textX);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            pack.Description,
            new Vector2(textX, row.Y + style.DescriptionY),
            descriptionRoom,
            pack.IsWarning ? s_warnTextColor : UiPalette.TextMuted,
            black,
            style.DescriptionScale);

        if (pack.IsLocked)
        {
            RectangleF source = this.SourcePill(font, in row, pack);
            UiText.DrawCenteredText(spriteBatch, font, SourceLabel(pack), in source, UiPalette.TextPrimary, black, style.PillScale);
            return;
        }

        float cursor = row.Right - style.EdgeInset;
        if (pack.HasScripts)
        {
            this.DrawBadge(spriteBatch, font, in row, GameText.Get("settings.mods_badge_scripts"), ref cursor, UiPalette.TextPrimary);
        }

        if (pack.HasConfig)
        {
            this.DrawBadge(spriteBatch, font, in row, GameText.Get("settings.mods_badge_config"), ref cursor, UiPalette.TextPrimary);
        }

        if (pack.HasAssets)
        {
            this.DrawBadge(spriteBatch, font, in row, GameText.Get("settings.mods_badge_assets"), ref cursor, UiPalette.TextPrimary);
        }

        if (pack.WarnBadge is { } warning)
        {
            this.DrawBadge(spriteBatch, font, in row, warning, ref cursor, s_warnTextColor);
        }
    }

    private static float Measure(BitmapFont font, string text, float scale) => font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private static string SourceLabel(ModPackRow pack) =>
        GameText.Get(pack.Kind == ModPackEmblemKind.ServerSynced ? "settings.mods_badge_server" : "settings.mods_badge_base");

    private RectangleF SourcePill(BitmapFont font, in RectangleF row, ModPackRow pack)
    {
        float width = Measure(font, SourceLabel(pack), style.PillScale) + style.LockedPillPad;
        return new RectangleF(row.Right - width - style.EdgeInset, row.Bottom - style.PillBottom, width, style.PillHeight);
    }

    // The room the description leaves for the badges.
    private float BadgesWidth(BitmapFont font, ModPackRow pack)
    {
        if (pack.IsLocked)
        {
            return Measure(font, SourceLabel(pack), style.PillScale) + style.PillSpan;
        }

        float total = 0f;
        if (pack.HasScripts)
        {
            total += Measure(font, GameText.Get("settings.mods_badge_scripts"), style.PillScale) + style.PillSpan;
        }

        if (pack.HasConfig)
        {
            total += Measure(font, GameText.Get("settings.mods_badge_config"), style.PillScale) + style.PillSpan;
        }

        if (pack.HasAssets)
        {
            total += Measure(font, GameText.Get("settings.mods_badge_assets"), style.PillScale) + style.PillSpan;
        }

        if (pack.WarnBadge is { } warning)
        {
            total += Measure(font, warning, style.PillScale) + style.PillSpan;
        }

        return total;
    }

    // Badges are laid from the right edge leftwards; the cursor moves past each.
    private RectangleF NextPill(BitmapFont font, in RectangleF row, string label, ref float cursor)
    {
        float width = Measure(font, label, style.PillScale) + style.PillPad;
        cursor -= width;
        RectangleF pill = new(cursor, row.Bottom - style.PillBottom, width, style.PillHeight);
        cursor -= style.PillGap;
        return pill;
    }

    private void DrawPill(
        GeometryBatch geometry, BitmapFont font, in RectangleF row, string label, ref float cursor, ColorRgba fill, ColorRgba border)
    {
        RectangleF pill = this.NextPill(font, in row, label, ref cursor);
        ModPackEmblemRenderer.DrawPill(geometry, in pill, fill, border);
    }

    private void DrawBadge(SpriteBatch spriteBatch, BitmapFont font, in RectangleF row, string label, ref float cursor, ColorRgba color)
    {
        RectangleF pill = this.NextPill(font, in row, label, ref cursor);
        UiText.DrawCenteredText(spriteBatch, font, label, in pill, color, UiPalette.TextOutline, style.PillScale);
    }
}
