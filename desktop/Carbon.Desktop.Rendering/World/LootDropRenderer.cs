// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders ground loot drops (items and currencies) with bobbing animation, rarity beams, and lock rings.
/// </summary>
internal static class LootDropRenderer
{
    public static void Draw(GeometryBatch batch, IVectorArtLibrary? art, in RemoteEntityView remote, float animTime, bool reduceFlashes)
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
        // Prompt #19: a forged drop shows its sheen and an enchanted one its aura (packed EnchantGlow), as in the bag.
        Vector2 at = new(remote.Position.X, remote.Position.Y + bob);
        float px = batch.MinLineThickness > 0f ? batch.MinLineThickness : 1f;
        GraphicsQuality fx = batch.MinLineThickness > 0f ? GraphicsQuality.Medium : GraphicsQuality.Low;
        EnchantGlow glow = remote.IsLootLocked ? EnchantGlow.None : EnchantGlow.Unpack(remote.WeaponEnchantLines);
        Vector2 orbit = new(size * 0.55f, size * 0.4f);
        EnchantAura.DrawBehind(batch, lootArt, at, size / 20f, 0f, glow, px, orbit, animTime, fx);
        ForgeSheen.Draw(batch, lootArt, at, size / 20f, 0f, remote.WeaponUpgradeLevel, px, animTime, reduceFlashes ? GraphicsQuality.Low : fx, alpha, glow.Lines > 0);
        EnchantAura.DrawInFront(batch, at, glow, px, orbit, animTime, fx);
    }
}
