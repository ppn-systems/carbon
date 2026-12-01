// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders ground loot drops (items and currencies) with bobbing animation, rarity beams, and lock rings.
/// </summary>
internal static class LootDropRenderer
{
    public static void Draw(GeometryBatch batch, IVectorArtStore? art, in RemoteEntityView remote, float animTime)
    {
        float bob = (MathF.Sin((animTime * 4.2f) + remote.NetworkId) * 2.8f) - 5f;
        byte alpha = remote.IsLootLocked ? (byte)105 : (byte)255;
        batch.FillCircle(new Vector2(remote.Position.X + 1f, remote.Position.Y + 4f), 8.5f, new ColorRgba(0, 0, 0, remote.IsLootLocked ? (byte)50 : (byte)95), 10);

        CompiledItemVectorArt? lootArt = null;
        bool hasArt = art is not null && remote.LootCurrency switch
        {
            LootCurrency.Gold => art.TryGetUiIcon("coin", out lootArt),
            LootCurrency.Diamond => art.TryGetUiIcon("diamond", out lootArt),
            LootCurrency.None or _ => art.TryGetItem(remote.ArchetypeId, out lootArt),
        };
        if (!hasArt || lootArt is null)
        {
            batch.FillCircle(new Vector2(remote.Position.X, remote.Position.Y + bob), 6f, new ColorRgba(250, 204, 21, (byte)(240 * alpha / 255)), 10);
            return;
        }

        if (!remote.IsLootLocked)
        {
            ColorRgba beamCol = remote.WeaponUpgradeLevel > 0
                ? new ColorRgba(34, 211, 238, 70)
                : new ColorRgba(lootArt.AccentColor.R, lootArt.AccentColor.G, lootArt.AccentColor.B, 55);
            batch.FillRectangle(new RectangleF(remote.Position.X - 3f, remote.Position.Y - 22f, 6f, 24f), beamCol);
        }

        ColorRgba ringCol = remote.IsLootLocked
            ? new ColorRgba(148, 163, 184, 90)
            : remote.WeaponUpgradeLevel > 0
                ? new ColorRgba(34, 211, 238, 170)
                : new ColorRgba(lootArt.AccentColor.R, lootArt.AccentColor.G, lootArt.AccentColor.B, 140);
        batch.DrawCircle(new Vector2(remote.Position.X, remote.Position.Y + 2f), 10.5f, ringCol, 14, 1.2f);
        float size = remote.LootCurrency == LootCurrency.None ? 18f : 14f;
        VectorRigRenderer.DrawItemIcon(batch, lootArt, new Vector2(remote.Position.X, remote.Position.Y + bob), size, alpha: alpha);
        if (remote.WeaponEnchantLines > 0 && !remote.IsLootLocked)
        {
            // ADR-052: an enchanted drop twinkles with one pixel star per line around the icon.
            for (int i = 0; i < remote.WeaponEnchantLines && i < 4; i++)
            {
                float wave = MathF.Sin((animTime * 2.3f) + (i * 1.7f) + remote.NetworkId);
                if (wave > -0.1f)
                {
                    float a = (i * 1.57f) + 0.6f;
                    Vector2 at = new(remote.Position.X + (MathF.Cos(a) * 9f), remote.Position.Y + bob + (MathF.Sin(a) * 8f));
                    EnchantGlint.DrawStar(batch, at, 1f, wave > 0.6f ? 2 : 1, 0.9f);
                }
            }
        }
    }
}
