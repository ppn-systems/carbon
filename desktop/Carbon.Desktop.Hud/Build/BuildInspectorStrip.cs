// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The strip about one piece: its name and cost, what it does, and the hammer it still needs.</summary>
internal sealed class BuildInspectorStrip
{
    private const float Pad = 8f;

    private readonly CachedText[] _costs = CachedText.CreateArray(BuildSnapshot.MaxCosts);
    private readonly CachedText _need = new();

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, BuildSnapshot snapshot, IWorldInventoryView inventory, in RectangleF panel)
    {
        RectangleF strip = BuildPaletteLayout.GetInspectorRect(in panel);
        if (snapshot.Inspected is not { } piece)
        {
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch, font, GameText.Get("build.palette.pick"), in strip, strip.Width - (Pad * 2f), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        string title = GameText.StructureName(piece.Type);
        string hint = GameText.StructureHint(piece.Type);
        string? need = snapshot.InspectedHasHammer
            ? null
            : _need.Format("build.palette.need_hammer", new TextArg("tier", ItemRules.RequiredBuildToolTier(piece.ToolTier)));
        bool twoLines = hint.Length > 0 || need is not null;
        float top = strip.Y + (twoLines ? 3f : 11f);

        spriteBatch.DrawOutlinedString(font, title, new Vector2(strip.X + Pad, top), UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);
        this.DrawCosts(spriteBatch, font, snapshot, inventory, piece, in strip, top, strip.X + (Pad * 2f) + Width(font, title, UiMetrics.BodyScale));

        float needWidth = need is null ? 0f : Width(font, need, UiMetrics.CaptionScale) + Pad;
        if (need is not null)
        {
            spriteBatch.DrawOutlinedString(
                font, need, new Vector2(strip.Right - needWidth, strip.Y + 22f), UiPalette.DangerText, outline, 1, UiMetrics.CaptionScale);
        }

        if (hint.Length > 0)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch, font, hint, new Vector2(strip.X + Pad, strip.Y + 22f), strip.Width - (Pad * 2f) - needWidth, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }
    }

    // Right-aligned, last material first; a cost that would run into the name is left out.
    private void DrawCosts(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BuildSnapshot snapshot,
        IWorldInventoryView inventory,
        StructureDefinition piece,
        in RectangleF strip,
        float top,
        float leftEdge)
    {
        float right = strip.Right - Pad;
        if (inventory.IsCreativeBuildMode)
        {
            string free = GameText.Get("creative.free_build");
            spriteBatch.DrawOutlinedString(
                font, free, new Vector2(right - Width(font, free, UiMetrics.BodyScale), top), UiPalette.SuccessText, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
            return;
        }

        for (int c = Math.Min(piece.Cost.Count, _costs.Length) - 1; c >= 0; c--)
        {
            MaterialCost cost = piece.Cost[c];
            int carried = snapshot.Carried(c);
            int stored = snapshot.Stored(c);
            string name = ItemName(inventory, cost.ItemId);
            string text = stored > 0
                ? _costs[c].Format(
                    "build.palette.material_cost_storage",
                    new TextArg("item", name),
                    new TextArg("have", carried),
                    new TextArg("stored", stored),
                    new TextArg("need", cost.Quantity))
                : _costs[c].Format(
                    "build.palette.material_cost", new TextArg("item", name), new TextArg("have", carried), new TextArg("need", cost.Quantity));
            float width = Width(font, text, UiMetrics.BodyScale);
            if (right - width < leftEdge)
            {
                return;
            }

            right -= width;
            spriteBatch.DrawOutlinedString(
                font,
                text,
                new Vector2(right, top),
                carried + stored >= cost.Quantity ? UiPalette.SuccessText : UiPalette.DangerText,
                UiPalette.TextOutline,
                1,
                UiMetrics.BodyScale);
            right -= Pad * 2f;
        }
    }

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private static string ItemName(IWorldInventoryView inventory, string code) =>
        GameText.ItemName(code, inventory.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry) ? entry.Name : code);
}
