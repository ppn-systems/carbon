// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Rendering.World;

public sealed partial class WorldSceneRenderer
{
    private const float ShineSeconds = 0.08f;
    private const float SteadyShine = 0.5f;

    private void CollectVisibleObjects(
        ChunkWorld2D chunkWorld,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 playerPos,
        bool hasAimTile,
        int aimTileX,
        int aimTileY)
    {
        _groundKeys.Clear();
        _groundProps.Clear();
        _groundEntities.Clear();
        _groundRemotes.Clear();
        _canopyKeys.Clear();
        _canopyPayloads.Clear();
        _remnantList.Clear();
        _damagedProps.Clear();

        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < minX || cMinX > maxX || cMaxY < minY || cMinY > maxY)
            {
                continue;
            }

            int baseTileX = chunk.ChunkX * Chunk2D.Size;
            int baseTileY = chunk.ChunkY * Chunk2D.Size;

            for (int i = 0; i < chunk.Props.Count; i++)
            {
                MapProp prop = chunk.Props[i];
                if (prop.WorldPositionX + 96f < minX || prop.WorldPositionX - 96f > maxX ||
                    prop.WorldPositionY + 96f < minY || prop.WorldPositionY - 96f > maxY)
                {
                    continue;
                }

                if (prop.Destructibility.IsDestroyed)
                {
                    // Not while what stood there is still standing, or a rock has yet to break.
                    if (_propImpacts.Falls.Hides(baseTileX + prop.LocalTileX, baseTileY + prop.LocalTileY))
                    {
                        continue;
                    }

                    _remnantList.Add(new DestroyedPropRenderItem(in prop));
                    continue;
                }

                int propWx = baseTileX + prop.LocalTileX;
                int propWy = baseTileY + prop.LocalTileY;

                // Until the hero's blade arrives, it stands as it did before the blow the server has already counted.
                if (_propImpacts.TryGetUnstruck(propWx, propWy, out MapProp unstruck))
                {
                    prop = unstruck;
                }

                bool hasRecentHit = _propImpacts.TryGetHit(propWx, propWy, out PropHitState hitState);
                StruckLook look = this.LookOfStruck(in prop, hasRecentHit, in hitState);

                int propIdx = _groundProps.Count;
                _groundProps.Add(new PropRenderPayload(in prop, look.Trunk, look.HitFlash, look.ScaleY, look.Shine));
                _groundKeys.Add(new GroundSortKey(prop.GroundFootprintY, GroundItemKind.Prop, propIdx));
                if (VectorPropRenderer.TryGetLight(in prop, _art, out Vector2 propLightPos, out float propLightRadius, out ColorRgba propLightColor, out float propLightIntensity))
                {
                    _lights.Add(new PointLight(propLightPos, propLightRadius, propLightColor, propLightIntensity));
                }

                if (prop.HasCanopy)
                {
                    int canopyIdx = _canopyPayloads.Count;
                    _canopyPayloads.Add(new CanopyRenderPayload(in prop, look.CrownX));
                    _canopyKeys.Add(new CanopySortKey(prop.WorldPositionY, canopyIdx));
                }

                bool isHovered = hasAimTile && propWx == aimTileX && propWy == aimTileY;
                float distToPropSq = Vector2.DistanceSquared(playerPos, prop.WorldPosition);
                bool inActivePropScope = distToPropSq <= (256f * 256f);
                if (prop.Destructibility.IsDestructible &&
                    prop.Destructibility.MaxDurability > 0f &&
                    inActivePropScope &&
                    !_propImpacts.Falls.IsHeld(propWx, propWy) &&
                    (prop.Destructibility.HealthPercentage < 0.99f || hasRecentHit || isHovered))
                {
                    float alpha = hasRecentHit
                        ? Math.Clamp(hitState.BarTimer / 1.0f, 0f, 1f)
                        : 1f;
                    _damagedProps.Add(new DamagedPropOverlayMarker(
                        prop.WorldPosition + new Vector2(0f, prop.Category == PropCategory.Flora && prop.HasCanopy ? -prop.Radius - 22f : -prop.Radius - 10f),
                        prop.Destructibility.CurrentDurability,
                        prop.Destructibility.MaxDurability,
                        prop.Category == PropCategory.Mineral,
                        alpha));
                }
            }
        }
    }

    private void CollectFallingProps()
    {
        FallingProps falls = _propImpacts.Falls;
        for (int i = 0; i < falls.Count; i++)
        {
            _groundKeys.Add(new GroundSortKey(falls[i].Prop.GroundFootprintY + 0.1f, GroundItemKind.FallingProp, i));
        }
    }

    private void DrawFallingProp(in FallingProp fallen)
    {
        PropFallPose pose = PropFallPose.Sample(fallen.Kind, fallen.Age, this.Feel.ReduceMotion);
        if (pose.Opacity <= 0f)
        {
            return;
        }

        float radians = VectorPropRenderer.DamageLean(fallen.Prop) + (fallen.Side * pose.Radians);
        float flash = _propImpacts.TryGetHit(fallen.TileX, fallen.TileY, out PropHitState hit) ? this.FlashOf(in hit) : 0f;
        VectorPropRenderer.DrawFalling(_geometryBatch, fallen.Prop, _art, radians, pose.ScaleY, (byte)(255f * pose.Opacity), flash);
    }

    // The white of a struck prop, fading over its time of motion.
    private float FlashOf(in PropHitState hit) =>
        hit.ShakeTimer > 0f ? this.Feel.ScaleFlash(hit.ShakeTimer / PropImpactPresenter.ShakeSeconds * 0.72f) : 0f;

    // How a standing prop shows the last blow on it: where trunk and crown are pushed, its flash and its glint.
    private StruckLook LookOfStruck(in MapProp prop, bool struck, in PropHitState hit)
    {
        bool mineral = prop.Category == PropCategory.Mineral;
        bool steadyShine = mineral && this.Feel.ReduceFlashes && VectorPropRenderer.DamageStage(in prop) > 0;
        StruckLook look = new(Vector2.Zero, 0f, 0f, 1f, steadyShine ? SteadyShine : 0f);
        if (!struck || hit.ShakeTimer <= 0f)
        {
            return look;
        }

        float age = PropImpactPresenter.ShakeSeconds - hit.ShakeTimer;
        look = look with { HitFlash = this.FlashOf(in hit) };
        if (mineral && !this.Feel.ReduceFlashes && age < ShineSeconds)
        {
            look = look with { Shine = 1f };
        }

        if (this.Feel.ReduceMotion || this.Quality == GraphicsQuality.Low)
        {
            return look;
        }

        float step = PropStrikeMotion.CellWidth(WildPixels.Of(_geometryBatch)) * hit.Away;
        if (mineral)
        {
            return look with { Trunk = new Vector2(PropStrikeMotion.RockCells(age) * step, 0f) };
        }

        if (MapProp.IsTree(prop.Type))
        {
            float trunk = PropStrikeMotion.TrunkCells(age) * step;
            return look with { Trunk = new Vector2(trunk, 0f), CrownX = PropStrikeMotion.CrownCells(age) * step };
        }

        return look with { ScaleY = PropStrikeMotion.BushScaleY(age) };
    }

    private static bool IsInView(Vector2 position, float minX, float maxX, float minY, float maxY) =>
        position.X + 64f >= minX && position.X - 64f <= maxX && position.Y + 64f >= minY && position.Y - 64f <= maxY;

    private static Vector2 FloatOf(in RemoteCast cast, float tileSize) => new((cast.TileX + 0.5f) * tileSize, (cast.TileY + 0.5f) * tileSize);

    private void CollectActors(IWorldReadModel world, float minX, float maxX, float minY, float maxY, Vector2 viewCenter)
    {
        _actorFeetCount = 0;
        WorldSimulation sim = world.Simulation;
        ReadOnlySpan<Entity> active = sim.Entities.ActiveEntitiesSpan;
        for (int i = 0; i < active.Length; i++)
        {
            Entity entity = active[i];
            if (!sim.Entities.HasTransform(entity) || !sim.Entities.HasCollider(entity))
            {
                continue;
            }

            ref readonly Transform2D trans = ref sim.Entities.GetTransform(entity);
            ref readonly Collider2D col = ref sim.Entities.GetCollider(entity);
            int entIdx = _groundEntities.Count;
            _groundEntities.Add(entity);
            _groundKeys.Add(new GroundSortKey(trans.Position.Y + col.Radius, GroundItemKind.LocalEntity, entIdx));
            this.AddActorFeet(trans.Position, viewCenter);
        }

        // The dying first: what they dropped is held until they lie on the ground.
        DyingMonsterPresenter dying = _actors.Dying;
        _dyingCount = dying.Collect(world, _impact, this.Feel, this.Quality == GraphicsQuality.Low, _animTime);
        for (int i = 0; i < _dyingCount; i++)
        {
            _loot.NoteDeath(dying.IdOf(i), dying.FootOf(i), _animTime + dying.LandingIn(i));

            // A collapsing monster stays at its own depth: whoever stands in front of it covers it.
            _groundKeys.Add(new GroundSortKey(dying.FootOf(i).Y, GroundItemKind.DyingMonster, i));
            this.AddMonsterRankAura(dying.EntityOf(i), dying.FrameOf(i).Light);
        }

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        _loot.Observe(remotes, world.LocalPlayerInterpolatedPosition, _animTime);
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            // An angler outside the view is drawn while the float of their line is in it (ADR-153 D11).
            bool inView = IsInView(remote.Position, minX, maxX, minY, maxY) ||
                (remote.Cast.Cast != SeenCast.None &&
                    IsInView(FloatOf(remote.Cast, world.ChunkWorld.TileSize), minX, maxX, minY, maxY) &&
                    SeenCastStory.MomentOf(remote.Cast, this.Feel.ReduceMotion) != CastMoment.None);
            if (inView &&
                !(remote.Kind == EntityKind.LootDrop && _loot.IsHeld(remote.NetworkId)))
            {
                int remIdx = _groundRemotes.Count;
                _groundRemotes.Add(remote);
                _groundKeys.Add(new GroundSortKey(remote.Position.Y + remote.Radius, GroundItemKind.RemoteEntity, remIdx));
                this.AddActorFeet(remote.Position, viewCenter);
                this.AddMonsterRankAura(in remote, 1f);
            }
        }
    }

    // A figure on the floor of a house whose roof shows lies under the whole of it.
    private void SortFiguresUnderRoofs(IWorldReadModel world, RoofCover cover)
    {
        Span<GroundSortKey> keys = CollectionsMarshal.AsSpan(_groundKeys);
        for (int i = 0; i < keys.Length; i++)
        {
            GroundSortKey key = keys[i];
            Vector2 at;
            switch (key.Kind)
            {
                case GroundItemKind.LocalEntity:
                    at = world.Simulation.Entities.GetTransform(_groundEntities[key.Index]).Position;
                    break;
                case GroundItemKind.RemoteEntity:
                    at = _groundRemotes[key.Index].Position;
                    break;
                case GroundItemKind.DyingMonster:
                    at = _actors.Dying.FootOf(key.Index);
                    break;
                case GroundItemKind.Prop or GroundItemKind.FallingProp or GroundItemKind.HouseLayer or _:
                    continue;
            }

            keys[i] = new GroundSortKey(cover.SortY(at, key.SortY), key.Kind, key.Index);
        }
    }

    // Elite and boss monsters glow in the dark: a violet (elite) or pulsing crimson (boss) point light, so they read as threats at a distance.
    private void AddMonsterRankAura(in RemoteEntityView remote, float share)
    {
        // ADR-104 D4: a glowing pet lights the dark around it. A pet's trait travels as its weapon upgrade level.
        if (remote.Kind == EntityKind.Pet && remote.WeaponUpgradeLevel == (byte)PetTrait.Glow)
        {
            _lights.Add(new PointLight(remote.Position + new Vector2(0f, -remote.Radius), 130f, new ColorRgba(255, 214, 140), 0.6f));
            return;
        }

        if (remote.Kind != EntityKind.Monster || remote.Rank == MonsterRank.Normal || share <= 0f)
        {
            return;
        }

        Vector2 centre = remote.Position + new Vector2(0f, -remote.Radius);
        if (remote.Rank == MonsterRank.Boss)
        {
            float pulse = 0.85f + (0.15f * MathF.Sin(_animTime * 2.4f));
            _lights.Add(new PointLight(centre, 150f * pulse, new ColorRgba(255, 64, 48), 0.6f * pulse * share));
        }
        else
        {
            _lights.Add(new PointLight(centre, 72f, new ColorRgba(170, 96, 255), 0.35f * share));
        }
    }

    // Keeps at most MaxActorFeet feet positions, preferring those nearest the view centre (replaces the farthest kept one).
    private void AddActorFeet(Vector2 feet, Vector2 viewCenter)
    {
        if (_actorFeetCount < MaxActorFeet)
        {
            _actorFeet[_actorFeetCount++] = feet;
            return;
        }

        int farIdx = 0;
        float farDist = -1f;
        for (int i = 0; i < MaxActorFeet; i++)
        {
            float d = Vector2.DistanceSquared(_actorFeet[i], viewCenter);
            if (d > farDist)
            {
                farDist = d;
                farIdx = i;
            }
        }

        if (Vector2.DistanceSquared(feet, viewCenter) < farDist)
        {
            _actorFeet[farIdx] = feet;
        }
    }

    // Wind lean for every prop; low vegetation also gets the actor bend from FoliageTrample when bending is enabled.
    private float GroundPropSwayX(in MapProp prop, float tileSize, bool bendEnabled)
    {
        if (!FoliageTrample.IsTrampleable(prop.Type))
        {
            return 0f;
        }

        float swayX = WindField.SwayWithStrength(_animTime, prop.WorldPosition, _frameWindStrength, prop.Scale) * 0.5f;
        if (!bendEnabled)
        {
            return swayX;
        }

        float target = FoliageTrample.Bend(prop.WorldPosition, _actorFeet.AsSpan(0, _actorFeetCount));
        int tileX = (int)MathF.Floor(prop.WorldPositionX / tileSize);
        int tileY = (int)MathF.Floor(prop.WorldPositionY / tileSize);
        return swayX + _trample.Smooth(FoliageTrampleCache.TileKey(tileX, tileY), target);
    }

    private static void DrawDebugSolids(GeometryBatch batch, ChunkWorld2D chunkWorld, float tileSize, float minX, float minY, float maxX, float maxY)
    {
        foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
        {
            chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out float cMaxX, out float cMaxY);
            if (cMaxX < minX || cMinX > maxX || cMaxY < minY || cMinY > maxY)
            {
                continue;
            }

            for (int ly = 0; ly < Chunk2D.Size; ly++)
            {
                float tileWorldY = cMinY + (ly * tileSize);
                for (int lx = 0; lx < Chunk2D.Size; lx++)
                {
                    if (chunk.GetTile(lx, ly).IsSolid)
                    {
                        float tileWorldX = cMinX + (lx * tileSize);
                        batch.FillRectangle(new RectangleF(tileWorldX + 2f, tileWorldY + 2f, tileSize - 4f, tileSize - 4f), new ColorRgba(0, 0, 0, 70));
                    }
                }
            }
        }
    }

    private static void DrawTargetTileHighlight(GeometryBatch batch, IWorldInventoryView world, ChunkWorld2D chunkWorld, float tileSize, int tileX, int tileY)
    {
        float x = tileX * tileSize;
        float y = tileY * tileSize;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        ItemSlot active = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
        bool isPlaceable = active.Quantity > 0 &&
            world.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? archetype) &&
            archetype is { Category: ItemCategory.Placeable };

        if (isPlaceable)
        {
            MapTile tile = chunkWorld.GetTileAtWorld(tileX, tileY);
            bool occupied = chunkWorld.HasSolidPropAt(tileX, tileY) ||
                chunkWorld.HasGrowingTreeAt(tileX, tileY) ||
                chunkWorld.Buildings.TryGetStructure(tileX, tileY, out _) ||
                WaterWading.IsWater(tile.Biome) ||
                tile.IsSolid;
            ColorRgba tint = occupied ? new ColorRgba(239, 68, 68, 120) : new ColorRgba(34, 197, 94, 110);
            ColorRgba border = occupied ? new ColorRgba(248, 113, 113, 225) : new ColorRgba(74, 222, 128, 225);
            batch.FillRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), tint);
            batch.DrawRectangle(new RectangleF(x + 1f, y + 1f, tileSize - 2f, tileSize - 2f), border, 1.5f);
            return;
        }

        if (chunkWorld.TryPeekPropAt(tileX, tileY, out MapProp aimedProp) &&
            !aimedProp.Destructibility.IsDestroyed &&
            aimedProp.Destructibility.IsDestructible)
        {
            batch.DrawRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), new ColorRgba(250, 204, 21, 195), 1.6f);
        }
    }

    private readonly record struct DestroyedPropRenderItem(in MapProp Prop);

    private enum GroundItemKind : byte
    {
        Prop = 0,
        LocalEntity = 1,
        RemoteEntity = 2,
        DyingMonster = 3,
        FallingProp = 4,
        HouseLayer = 5,
    }

    private readonly record struct StruckLook(Vector2 Trunk, float CrownX, float HitFlash, float ScaleY, float Shine);

    private readonly struct GroundSortKey : IComparable<GroundSortKey>
    {
        public readonly float SortY;
        public readonly int Index;
        public readonly GroundItemKind Kind;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GroundSortKey(float sortY, GroundItemKind kind, int index)
        {
            this.SortY = sortY;
            this.Kind = kind;
            this.Index = index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(GroundSortKey other) => this.SortY.CompareTo(other.SortY);
    }

    private readonly struct PropRenderPayload(in MapProp prop, Vector2 shakeOffset, float hitFlash, float scaleY, float shine)
    {
        public readonly MapProp Prop = prop;
        public readonly Vector2 ShakeOffset = shakeOffset;
        public readonly float HitFlash = hitFlash;
        public readonly float ScaleY = scaleY;
        public readonly float Shine = shine;
    }

    private readonly struct CanopySortKey : IComparable<CanopySortKey>
    {
        public readonly float SortY;
        public readonly int Index;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CanopySortKey(float sortY, int index)
        {
            this.SortY = sortY;
            this.Index = index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(CanopySortKey other) => this.SortY.CompareTo(other.SortY);
    }

    private readonly struct CanopyRenderPayload(in MapProp prop, float shakeX)
    {
        public readonly MapProp Prop = prop;
        public readonly float ShakeX = shakeX;
    }
}
