// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Minimap.WorldMap.Marks;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Minimap;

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
        if (icon.Kind == MinimapIconKind.Village)
        {
            DrawArtOrDot(batch, art, "minimap_village", icon.Position, icon.IsRimHint ? 10f : 15f);
        }
        else if (icon.Kind == MinimapIconKind.Trader)
        {
            DrawArtOrDot(batch, art, "minimap_trader", icon.Position, 10f);
        }
        else if (icon.Kind == MinimapIconKind.Blacksmith)
        {
            DrawArtOrDot(batch, art, "minimap_smith", icon.Position, 10f);
        }
        else if (icon.Kind is MinimapIconKind.CaveExit or MinimapIconKind.DeepAscent && icon.IsRimHint)
        {
            Vector2 offset = icon.Position - map.Center;
            Vector2 dir = offset.LengthSquared() > 1e-4f ? Vector2.Normalize(offset) : new Vector2(0f, -1f);
            float pulse = 6.6f + (0.7f * MathF.Sin(animTime * 4.5f));
            MapPinGlyphs.DrawDirectionArrow(batch, icon.Position, dir, pulse, new ColorRgba(56, 189, 248, 255));
        }
        else
        {
            ActorGlyphs.DrawActorMarker(batch, icon.Kind, icon.Position);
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
