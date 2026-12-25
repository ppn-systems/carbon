// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Names over loot lying near the player: outlined text over a soft quad.</summary>
internal static class LootLabelRenderer
{
    private const float LabelRadiusSq = 175f * 175f;
    private const float Rise = 30f;

    public static void DrawGeometry(
        GeometryBatch batch,
        BitmapFont font,
        GameFontSet? fontSet,
        CameraRig2D cameraRig,
        IWorldReadModel world,
        BuildingGrid? buildings,
        HousesInView? interiorHouses,
        int activeBuilding,
        LootDropTracker loot)
    {
        Span<char> buffer = stackalloc char[128];
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (!IsLabelled(in r, world, buildings, interiorHouses, activeBuilding) || loot.IsHeld(r.NetworkId))
            {
                continue;
            }

            Vector2 world2d = r.Position;
            Vector2 screen = cameraRig.Camera.WorldToScreen(in world2d);
            ReadOnlySpan<char> label = FormatLootLabel(in r, buffer);
            RectangleF quad = QuadOf(screen, label, FontOf(in r, font, fontSet));
            NameplateStyle.DrawSoftQuad(batch, in quad, 1f);
        }
    }

    public static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        GameFontSet? fontSet,
        CameraRig2D cameraRig,
        IWorldReadModel world,
        BuildingGrid? buildings,
        HousesInView? interiorHouses,
        int activeBuilding,
        LootDropTracker loot)
    {
        Span<char> buffer = stackalloc char[128];
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (!IsLabelled(in r, world, buildings, interiorHouses, activeBuilding) || loot.IsHeld(r.NetworkId))
            {
                continue;
            }

            Vector2 world2d = r.Position;
            Vector2 screen = cameraRig.Camera.WorldToScreen(in world2d);
            ReadOnlySpan<char> label = FormatLootLabel(in r, buffer);
            BitmapFont labelFont = FontOf(in r, font, fontSet);
            TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
            ColorRgba color = r.WeaponUpgradeLevel > 0 ? UiPalette.LootEnhancedName : UiPalette.LootName;
            Vector2 pos = new(MathF.Floor(screen.X - (size.Width * 0.5f)), MathF.Floor(screen.Y - Rise));
            spriteBatch.DrawOutlinedString(labelFont, label, pos, color, UiPalette.TextOutline, 1, 1f);
        }
    }

    /// <summary>Gets the soft quad of a label: measured with the font the label is drawn in.</summary>
    internal static RectangleF QuadOf(Vector2 screen, ReadOnlySpan<char> label, BitmapFont labelFont)
    {
        TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
        return new RectangleF(MathF.Floor(screen.X - (size.Width * 0.5f)) - 4f, MathF.Floor(screen.Y - Rise), size.Width + 8f, size.Height);
    }

    private static bool IsLabelled(in RemoteEntityView r, IWorldReadModel world, BuildingGrid? buildings, HousesInView? interiorHouses, int activeBuilding) =>
        r.Kind == EntityKind.LootDrop && !string.IsNullOrEmpty(r.Name) &&
        Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, r.Position) <= LabelRadiusSq &&
        (activeBuilding < 0 || interiorHouses is null || buildings is null || interiorHouses.IsWorldPositionInBuilding(buildings, r.Position, activeBuilding));

    internal static BitmapFont FontOf(in RemoteEntityView r, BitmapFont font, GameFontSet? fontSet) =>
        r.WeaponUpgradeLevel > 0 ? (fontSet?.Arcane ?? font) : font;

    private static ReadOnlySpan<char> FormatLootLabel(in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            if (buffer.Length > 2 &&
                r.WeaponUpgradeLevel.TryFormat(buffer[1..], out int digits, provider: CultureInfo.InvariantCulture) &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{r.WeaponUpgradeLevel} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                if (r.LootCount.TryFormat(buffer[pos..], out int digits, provider: CultureInfo.InvariantCulture))
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{r.LootCount}";
        }

        return r.Name.AsSpan();
    }
}
