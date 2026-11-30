// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Renders non-rigged world entities (projectiles with point lights and ground loot drops).
/// </summary>
internal static class ProjectileAndLootRenderer
{
    public static void DrawLootDrop(GeometryBatch batch, IVectorArtStore? art, in RemoteEntityView remote, float animTime)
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
    }

    public static void DrawProjectile(GeometryBatch batch, in RemoteEntityView proj, List<PointLight> lights)
    {
        Vector2 vel = proj.Velocity.LengthSquared() > 1e-4f
            ? Vector2.Normalize(proj.Velocity)
            : Vector2.UnitX;
        Vector2 perp = new(-vel.Y, vel.X);
        Vector2 pos = proj.Position + new Vector2(0f, -8f);

        switch (proj.ArchetypeId)
        {
            case 2: // ArcaneBolt (blue/cyan energy orb + trail)
                batch.DrawLine(pos - (vel * 12f), pos, new ColorRgba(56, 189, 248, 175), 3.4f);
                batch.FillCircle(pos, 5.2f, new ColorRgba(56, 189, 248, 225), 10);
                batch.FillCircle(pos, 2.8f, new ColorRgba(224, 242, 254, 255), 8);
                lights.Add(new PointLight(pos, 48f, new ColorRgba(56, 189, 248), 0.55f));
                break;

            case 4: // DarkBolt (Ash Wraith violet flame bolt)
                batch.DrawLine(pos - (vel * 11f), pos, new ColorRgba(168, 85, 247, 185), 3.2f);
                batch.FillCircle(pos, 5.0f, new ColorRgba(147, 51, 234, 230), 10);
                batch.FillCircle(pos, 2.4f, new ColorRgba(245, 208, 254, 255), 8);
                lights.Add(new PointLight(pos, 42f, new ColorRgba(192, 132, 252), 0.45f));
                break;

            case 6: // Shaman Hex Bolt (bright violet/magenta hex orb)
                batch.DrawLine(pos - (vel * 13f), pos, new ColorRgba(217, 70, 239, 195), 3.6f);
                batch.FillCircle(pos, 5.8f, new ColorRgba(168, 85, 247, 235), 12);
                batch.FillCircle(pos, 2.8f, new ColorRgba(250, 232, 255, 255), 8);
                lights.Add(new PointLight(pos, 52f, new ColorRgba(217, 70, 239), 0.55f));
                break;

            case 3: // CrystalArrow (glowing prism arrow)
                batch.DrawLine(pos - (vel * 11f), pos + (vel * 6f), new ColorRgba(34, 211, 238, 235), 2.2f);
                batch.FillTriangle(pos + (vel * 9f), pos + (vel * 2f) + (perp * 3.0f), pos + (vel * 2f) - (perp * 3.0f), new ColorRgba(224, 242, 254, 255));
                lights.Add(new PointLight(pos, 36f, new ColorRgba(34, 211, 238), 0.35f));
                break;

            case 5: // BoneArrow (Skeleton Archer crimson-tipped arrow)
                batch.DrawLine(pos - (vel * 10f), pos + (vel * 5f), new ColorRgba(226, 232, 240, 230), 1.8f);
                batch.FillTriangle(pos + (vel * 8.5f), pos + (vel * 2f) + (perp * 2.6f), pos + (vel * 2f) - (perp * 2.6f), new ColorRgba(244, 63, 94, 255));
                break;

            default: // 1: Hunting Arrow
                batch.DrawLine(pos - (vel * 10f), pos + (vel * 5f), new ColorRgba(217, 119, 6, 240), 1.9f);
                batch.FillTriangle(pos + (vel * 8.5f), pos + (vel * 2f) + (perp * 2.8f), pos + (vel * 2f) - (perp * 2.8f), new ColorRgba(248, 250, 252, 255));
                break;
        }
    }
}
