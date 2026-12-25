// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>What lies over the minimap's terrain: marks, pins, party, quest and hunt, and the player's facing arrow.</summary>
internal sealed class MinimapOverlayPainter
{
    private const int MaxIcons = 160;

    private static readonly ColorRgba s_playerFill = new(255, 255, 255, 255);
    private static readonly ColorRgba s_arrowOutline = new(15, 23, 42, 255);
    private static readonly ColorRgba s_npc = new(250, 204, 21, 255);
    private static readonly ColorRgba s_target = new(250, 204, 21, 255);

    private readonly BalloonLocator _balloon = new();
    private readonly MinimapIcon[] _icons = new MinimapIcon[MaxIcons];

    /// <summary>Draws the marks of <paramref name="view"/>, the player's arrow on top.</summary>
    public void Draw(
        GeometryBatch batch,
        in MinimapView view,
        IWorldTerrainView world,
        INpcCapabilityLookup npcs,
        ulong lockedTargetNetworkId,
        IVectorArtLibrary? art,
        in RectangleF map,
        PartyView? party,
        IReadOnlyList<PartyPingView> pings,
        ExploredMapArchive? archive,
        MapPins? pins,
        float animTime)
    {
        if (world.LocalTreasure is { IsHunting: true } hunt)
        {
            Vector2 centre = view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f);
            float half = map.Width * 0.5f * 0.7f; // the square inside the round map
            RectangleF plot = new(map.Center.X - half, map.Center.Y - half, half * 2f, half * 2f);
            TreasureCircle.Draw(batch, centre, hunt.RadiusTiles * view.PixelsPerTile, in plot);
            Vector2 offset = centre - map.Center;
            if (offset.Length() > (map.Width * 0.5f) - 8f)
            {
                // Off the radar: an arrow on the rim says which way to walk.
                Vector2 direction = Vector2.Normalize(offset);
                MapPinGlyphs.DrawDirectionArrow(batch, map.Center + (direction * ((map.Width * 0.5f) - 8f)), direction, 6.6f, TreasureCircle.Color);
            }
        }

        if (world.WorldBoss is { IsOnMap: true } boss)
        {
            Vector2 spot = view.Project(boss.Position.X / MathF.Max(1f, world.ChunkWorld.TileSize), boss.Position.Y / MathF.Max(1f, world.ChunkWorld.TileSize));
            Vector2 offset = spot - map.Center;
            float rim = (map.Width * 0.5f) - 9f;
            if (offset.Length() > rim)
            {
                Vector2 direction = Vector2.Normalize(offset);
                MapPinGlyphs.DrawDirectionArrow(batch, map.Center + (direction * rim), direction, 7.4f, WorldBossMarker.Color);
            }
            else
            {
                WorldBossMarker.Draw(batch, spot, 5f, animTime);
            }
        }

        int iconCount = MinimapIconCollector.Collect(world.ChunkWorld, world.RemoteEntities, npcs, lockedTargetNetworkId, in view, world.ChunkWorld.TileSize, _icons, _balloon.Find(world.ChunkWorld));

        CompiledItemVectorArt? village = null;
        CompiledItemVectorArt? trader = null;
        CompiledItemVectorArt? smith = null;
        _ = art?.TryGetUiIcon("minimap_village", out village);
        _ = art?.TryGetUiIcon("minimap_trader", out trader);
        _ = art?.TryGetUiIcon("minimap_smith", out smith);

        for (int i = 0; i < iconCount; i++)
        {
            MinimapIcon icon = _icons[i];
            switch (icon.Kind)
            {
                case MinimapIconKind.Village:
                    DrawArtOrDot(batch, village, icon.Position, icon.IsRimHint ? 10f : 15f, s_npc);
                    break;
                case MinimapIconKind.Trader:
                    DrawArtOrDot(batch, trader, icon.Position, 10f, s_npc);
                    break;
                case MinimapIconKind.Blacksmith:
                    DrawArtOrDot(batch, smith, icon.Position, 10f, s_npc);
                    break;
                case MinimapIconKind.CaveEntrance:
                    MapPinGlyphs.DrawCaveEntranceMarker(batch, icon.Position, icon.IsRimHint ? 3.8f : 5.0f);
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
                        MapPinGlyphs.DrawCaveExitMarker(batch, icon.Position, 5.2f);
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
                default:
                    MapPinGlyphs.DrawActorMarker(batch, icon.Kind, icon.Position);
                    break;
            }

            if (icon.IsLockedTarget)
            {
                batch.DrawCircle(icon.Position, 5f, s_target, 12, 1.2f);
            }
        }

        for (int i = 0; party is { } members && i < members.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(members, i))
            {
                Vector2 at = view.ProjectWorld(new Vector2(members.Members[i].X, members.Members[i].Y), world.ChunkWorld.TileSize);
                PartyMapMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in view, at), 4f);
            }
        }

        for (int i = 0; i < pings.Count; i++)
        {
            PartyPingView ping = pings[i];
            Vector2 at = view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f);
            PartyPingMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in view, at), 5f, ping.Kind);
        }

        if (archive is not null)
        {
            if (archive.LastDeathTile is (float dtx, float dty))
            {
                Vector2 dp = view.Project(dtx, dty);
                if (MinimapIconCollector.IsInsideCircle(in view, dp, 5f))
                {
                    MapPinGlyphs.DrawDeathMarker(batch, dp, 4.4f);
                }
            }

            ReadOnlyCollection<MapPinEntry> all = pins!.All;
            for (int i = 0; i < all.Count; i++)
            {
                MapPinEntry pin = all[i];
                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (MinimapIconCollector.IsInsideCircle(in view, pp, 5f))
                {
                    MapPinGlyphs.DrawPin(batch, pp, pin.Icon, 5.2f, isActiveRoute: pin.Id == archive.ActivePinId);
                }
            }

            if (archive.TryGetActiveTarget(out MapNavigationTarget target) && target.OtherWorldId is null)
            {
                float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
                Vector2 playerTile = world.LocalPlayerInterpolatedPosition / tileSize;
                Vector2 deltaTiles = new(target.TileX - playerTile.X, target.TileY - playerTile.Y);
                Vector2 dir = deltaTiles.LengthSquared() > 1e-4f ? Vector2.Normalize(deltaTiles) : new Vector2(0f, -1f);
                ColorRgba pinColor = MapPinGlyphs.GetPinColor(target.Icon);

                // Clamp directional arrow along the minimap inner border when the target is outside view.
                Vector2 projected = view.Project(target.TileX, target.TileY);
                if (!MinimapIconCollector.IsInsideCircle(in view, projected, 7f))
                {
                    Vector2 edgePoint = map.Center + (dir * ((map.Width * 0.5f) - 9f));
                    float pulse = 7.2f + (0.8f * MathF.Sin(animTime * 5f));
                    MapPinGlyphs.DrawDirectionArrow(batch, edgePoint, dir, pulse, pinColor);
                }
            }
        }

        if (world is IWorldQuestView quests && quests.TryGetQuestMarker(out QuestMarker quest))
        {
            Vector2 goal = view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f);
            if (quest.Kind == QuestMarkerKind.Area)
            {
                float half = map.Width * 0.5f * 0.7f; // the square inside the round map
                RectangleF plot = new(map.Center.X - half, map.Center.Y - half, half * 2f, half * 2f);
                QuestGoalGlyph.DrawArea(batch, goal, QuestMarker.AreaRadiusTiles * view.PixelsPerTile, in plot);
            }

            if (!MinimapIconCollector.IsInsideCircle(in view, goal, 7f))
            {
                Vector2 offset = goal - map.Center;
                goal = map.Center + (Vector2.Normalize(offset) * ((map.Width * 0.5f) - 9f));
            }

            QuestGoalGlyph.Draw(batch, goal, 5.5f + (0.6f * MathF.Sin(animTime * 4.5f)));
        }

        DrawPlayerArrow(batch, map.Center, world.LocalFacingDirection);
    }

    private static void DrawPlayerArrow(GeometryBatch batch, Vector2 center, Vector2 facing)
    {
        (Vector2 tip, Vector2 left, Vector2 right) = MinimapRadarWidget.GetArrow(center, facing);
        const float outlineGrow = 1.35f;
        batch.FillTriangle(
            center + ((tip - center) * outlineGrow),
            center + ((left - center) * outlineGrow),
            center + ((right - center) * outlineGrow),
            s_arrowOutline);
        batch.FillTriangle(tip, left, right, s_playerFill);
    }

    private static void DrawArtOrDot(GeometryBatch batch, CompiledItemVectorArt? art, Vector2 position, float size, ColorRgba fallback)
    {
        if (art is not null)
        {
            VectorRigRenderer.DrawItemIcon(batch, art, position, size);
        }
        else
        {
            batch.FillCircle(position, 3f, fallback, 10);
        }
    }
}
