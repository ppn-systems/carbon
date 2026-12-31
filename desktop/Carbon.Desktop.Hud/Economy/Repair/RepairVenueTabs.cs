// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>The two venues under the list when both are in reach: the free station and the master blacksmith.</summary>
internal static class RepairVenueTabs
{
    private const float Gap = 4f;
    private const float Height = 28f;

    internal static RectangleF Rect(float ox, float oy, RepairVenue venue)
    {
        RectangleF area = RepairLayout.Venue(ox, oy);
        float width = MathF.Floor((area.Width - Gap) * 0.5f);
        float x = venue == RepairVenue.Blacksmith ? area.X + width + Gap : area.X;
        return new RectangleF(x, area.Y + MathF.Floor((area.Height - Height) * 0.5f), width, Height);
    }

    /// <summary>Takes a press on a venue; nothing where only one is in reach.</summary>
    public static bool TryHit(Vector2 mouse, float ox, float oy, IWorldEconomyView economy, out RepairVenue venue)
    {
        venue = Rect(ox, oy, RepairVenue.Station).Contains(mouse) ? RepairVenue.Station
            : Rect(ox, oy, RepairVenue.Blacksmith).Contains(mouse) ? RepairVenue.Blacksmith
            : RepairVenue.None;
        return venue != RepairVenue.None && RepairPlaces.HasBoth(economy);
    }

    public static void CollectFocus(HudFocusTargets targets, float ox, float oy, IWorldEconomyView economy)
    {
        if (RepairPlaces.HasBoth(economy))
        {
            targets.Add(Rect(ox, oy, RepairVenue.Station));
            targets.Add(Rect(ox, oy, RepairVenue.Blacksmith));
        }
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, float ox, float oy, RepairVenue shown, Vector2? mouse, bool pointerDown)
    {
        DrawChip(spriteBatch, skin, ox, oy, RepairVenue.Station, shown, mouse, pointerDown);
        DrawChip(spriteBatch, skin, ox, oy, RepairVenue.Blacksmith, shown, mouse, pointerDown);
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, RepairTable table, int tier, RepairVenue shown, float ox, float oy)
    {
        string station = GameText.Get(RepairPlaces.IsAnvil(table, tier) ? "repair.tab.anvil" : "repair.tab.workbench");
        DrawLabel(spriteBatch, font, station, Rect(ox, oy, RepairVenue.Station), shown == RepairVenue.Station);
        DrawLabel(spriteBatch, font, GameText.Get("repair.tab.blacksmith"), Rect(ox, oy, RepairVenue.Blacksmith), shown == RepairVenue.Blacksmith);
    }

    private static void DrawChip(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, float ox, float oy, RepairVenue venue, RepairVenue shown, Vector2? mouse, bool pointerDown)
    {
        RectangleF chip = Rect(ox, oy, venue);
        if (venue == shown)
        {
            skin.DrawInset(spriteBatch, in chip, UiPalette.SlotSelectedFill, UiPalette.BorderActive);
        }
        else
        {
            UiButton.Draw(spriteBatch, skin, in chip, UiButtonKind.Secondary, UiButton.Resolve(in chip, mouse, pointerDown));
        }
    }

    private static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, string label, RectangleF chip, bool shown) =>
        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, label, in chip, chip.Width - 8f, shown ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
}
