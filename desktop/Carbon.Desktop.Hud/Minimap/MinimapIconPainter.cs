// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.VectorArt.Interface;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The icons of places and figures on the minimap, one rank at a time.</summary>
internal sealed class MinimapIconPainter
{
    private static readonly ColorRgba s_npc = new(250, 204, 21, 255);
    private static readonly ColorRgba s_target = new(251, 146, 60, 255);

    /// <summary>Draws those of <paramref name="icons"/> that have <paramref name="rank"/>.</summary>
    public void Draw(GeometryBatch batch, ReadOnlySpan<MinimapIcon> icons, MapMarkRank rank, IVectorArtLibrary? art, in RectangleF map, float animTime)
    {
        for (int i = 0; i < icons.Length; i++)
        {
            MinimapIcon icon = icons[i];
            if (MapIconRank.Of(icon.Kind) != rank)
            {
                continue;
            }

            Draw(batch, in icon, art, in map, animTime);
            if (icon.IsLockedTarget)
            {
                batch.DrawCircle(icon.Position, 5f, s_target, 12, 1.2f);
            }
        }
    }

    private static void Draw(GeometryBatch batch, in MinimapIcon icon, IVectorArtLibrary? art, in RectangleF map, float animTime)
    {
        switch (icon.Kind)
        {
            case MinimapIconKind.Village:
                DrawArtOrDot(batch, art, "minimap_village", icon.Position, icon.IsRimHint ? 10f : 15f);
                break;
            case MinimapIconKind.Trader:
                DrawArtOrDot(batch, art, "minimap_trader", icon.Position, 10f);
                break;
            case MinimapIconKind.Blacksmith:
                DrawArtOrDot(batch, art, "minimap_smith", icon.Position, 10f);
                break;
            case MinimapIconKind.CaveEntrance:
                LandmarkGlyphs.DrawCaveEntrance(batch, icon.Position, 1f);
                break;
            case MinimapIconKind.CaveExit:
                if (icon.IsRimHint)
                {
                    Vector2 offset = icon.Position - map.Center;
                    Vector2 dir = offset.LengthSquared() > 1e-4f ? Vector2.Normalize(offset) : new Vector2(0f, -1f);
                    float pulse = 6.6f + (0.7f * MathF.Sin(animTime * 4.5f));
                    MapPinGlyphs.DrawDirectionArrow(batch, icon.Position, dir, pulse, new ColorRgba(56, 189, 248, 255));
                }
                else
                {
                    LandmarkGlyphs.DrawCaveExit(batch, icon.Position, 1f);
                }

                break;
            case MinimapIconKind.Shrine:
            case MinimapIconKind.Npc:
            case MinimapIconKind.Player:
            case MinimapIconKind.Monster:
            case MinimapIconKind.MonsterElite:
            case MinimapIconKind.MonsterBoss:
            case MinimapIconKind.WanderingTrader:
            case MinimapIconKind.Airship:
            case MinimapIconKind.Motherlode:
            case MinimapIconKind.OutpostHeld:
            case MinimapIconKind.OutpostFreed:
            case MinimapIconKind.Inn:
            case MinimapIconKind.Lighthouse:
            case MinimapIconKind.HotSpring:
            case MinimapIconKind.Shipwreck:
            case MinimapIconKind.SunkenTemple:
            default:
                ActorGlyphs.DrawActorMarker(batch, icon.Kind, icon.Position);
                break;
        }
    }

    private static void DrawArtOrDot(GeometryBatch batch, IVectorArtLibrary? art, string id, Vector2 position, float size)
    {
        CompiledItemVectorArt? sign = null;
        _ = art?.TryGetUiIcon(id, out sign);
        if (sign is not null)
        {
            InterfaceArt.Icon(batch, sign, position, size);
        }
        else
        {
            batch.FillCircle(position, 3f, s_npc, 10);
        }
    }
}
