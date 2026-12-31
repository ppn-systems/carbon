// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Activities.Bosses;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>What lies over the minimap's terrain: marks, pins, party, quest and hunt, and the hero's arrow.</summary>
internal sealed class MinimapOverlayPainter
{
    private const int MaxIcons = 160;

    private readonly BalloonLocator _balloon = new();
    private readonly MinimapIcon[] _icons = new MinimapIcon[MaxIcons];
    private readonly MinimapIconPainter _iconPainter = new();

    /// <summary>Gets or sets the places the explored map holds.</summary>
    public IReadOnlyList<MapLandmark>? Seen { get; set; }

    /// <summary>Draws the marks of <paramref name="view"/>, the hero's arrow on top.</summary>
    public void Draw(
        GeometryBatch batch,
        in MinimapView view,
        INpcCapabilityLookup npcs, IWorldTerrainView terrain, IHeroPose pose, IQuestSession quests,
        ulong lockedTargetNetworkId,
        IVectorArtLibrary? art,
        in RectangleF map,
        PartyView? party,
        IReadOnlyList<PartyPingView> pings,
        MapPins? pins,
        WayMarker? way,
        in MapLook look)
    {
        float animTime = look.Motion;
        if (terrain.Treasure.View is { IsHunting: true } hunt)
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

        // Lowest rank first, so a higher one lies on top (prompt 284 D6).
        int iconCount = MinimapIconCollector.Collect(terrain.ChunkWorld, terrain.RemoteEntities, npcs, lockedTargetNetworkId, in view,
            terrain.ChunkWorld.TileSize, _icons, _balloon.Find(terrain.ChunkWorld), this.Seen);
        ReadOnlySpan<MinimapIcon> icons = _icons.AsSpan(0, iconCount);
        _iconPainter.Draw(batch, icons, MapMarkRank.Monster, art, in map, animTime);
        _iconPainter.Draw(batch, icons, MapMarkRank.Folk, art, in map, animTime);
        if (pins is not null && way is not null)
        {
            MinimapPinPainter.DrawPins(batch, in view, pins, way);
        }

        _iconPainter.Draw(batch, icons, MapMarkRank.Village, art, in map, animTime);

        for (int i = 0; party is { } members && i < members.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(members, i))
            {
                Vector2 at = view.ProjectWorld(new Vector2(members.Members[i].X, members.Members[i].Y), terrain.ChunkWorld.TileSize);
                PartyMapMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in view, at), 1f);
            }
        }

        if (terrain.WorldBoss.View is { IsOnMap: true } boss)
        {
            Vector2 spot = view.Project(boss.Position.X / MathF.Max(1f, terrain.ChunkWorld.TileSize),
                boss.Position.Y / MathF.Max(1f, terrain.ChunkWorld.TileSize));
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

        for (int i = 0; i < pings.Count; i++)
        {
            PartyPingView ping = pings[i];
            Vector2 at = view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f);
            PartyPingMarkers.Draw(batch, MinimapIconCollector.ClampToRim(in view, at), 5f, ping.Kind);
        }

        if (quests.TryGetMarker(out QuestMarker quest))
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

        if (pins is not null && way is not null)
        {
            MinimapPinPainter.DrawGuide(batch, in view, terrain, pins, way, in map, animTime);
        }

        HeroRing.Draw(batch, map.Center, in look);
        HeroMark.Draw(batch, map.Center, pose.Facing, HeroMark.MinimapSize);
    }
}
