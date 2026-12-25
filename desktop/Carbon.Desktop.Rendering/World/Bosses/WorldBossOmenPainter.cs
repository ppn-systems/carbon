// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Bosses;

/// <summary>Draws <see cref="WorldBossOmen"/> where the scheduled boss will rise and shakes the view in its last seconds.</summary>
internal sealed class WorldBossOmenPainter
{
    private const float SightUnits = 900f;
    private const float ShakeTiles = 12f;
    private const float ShakeSeconds = 10f;
    private const float Trauma = 0.08f;
    private const float GlowFrom = 60f;

    private static readonly ColorRgba s_plainGround = new(110, 104, 92, 255);
    private static readonly ColorRgba s_unknown = new(200, 120, 220, 255);

    private readonly ArrivalCell[] _cells = new ArrivalCell[WorldBossOmen.Budget];
    private DateTimeOffset _rises;
    private Vector2 _place;
    private ushort _species;
    private int _shaken = -1;

    /// <summary>Draws this frame's omen, flat on the ground and over it.</summary>
    public void Draw(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        List<PointLight> lights,
        bool low,
        DateTimeOffset now)
    {
        WorldBossView boss = world.WorldBoss;
        if (boss.Phase == WorldBossPhase.Announced)
        {
            _rises = boss.EndsAt;
            _place = boss.Position;
            _species = boss.Species;
        }
        else if (boss.Phase != WorldBossPhase.Active)
        {
            _rises = default;
        }

        if (_rises == default)
        {
            return;
        }

        float left = (float)(_rises - now).TotalSeconds;
        Vector2 player = world.LocalPlayerInterpolatedPosition;
        float distance = Vector2.DistanceSquared(player, _place);
        if (!WorldBossOmen.Shows(left) || distance > SightUnits * SightUnits)
        {
            return;
        }

        float tile = world.ChunkWorld.TileSize;
        byte biome = (byte)world.ChunkWorld.PeekTileAtWorld((int)MathF.Floor(_place.X / tile), (int)MathF.Floor(_place.Y / tile)).Biome;
        ColorRgba ground = art is not null && art.TryGetBiome(biome, out VectorArt.Biomes.CompiledBiomeArt? look) ? look.GroundColor : s_plainGround;
        ColorRgba colour = art is not null && art.TryGetMonster(_species, out CompiledVectorRig? rig)
            ? rig.AccentColor
            : s_unknown;

        ArrivalStyle style = new(feel.ReduceMotion, feel.ReduceFlashes, low);
        ArrivalCells cells = new(_cells);
        WorldBossOmen.Cells(left, ground, colour, in style, ref cells);
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < cells.Count; i++)
        {
            ref readonly ArrivalCell cell = ref _cells[i];
            CellSquare.Draw(batch, _place + cell.Offset, cell.Width, cell.Height, cell.Colour, pixel);
        }

        // The glow from below, in the boss's colour: faint at first, bright as the ground gives way.
        float near = Math.Clamp((GlowFrom - left) / GlowFrom, 0f, 1f);
        float fade = left < 0f ? 1f + (left / WorldBossOmen.GoneAfter) : 1f;
        if (near > 0f)
        {
            lights.Add(new PointLight(_place, 90f + (90f * near), colour, (0.3f + (0.55f * near)) * fade));
        }

        int second = (int)MathF.Ceiling(left);
        if (left > 0f && left <= ShakeSeconds && second != _shaken && feel.ScreenShake && !feel.ReduceMotion &&
            distance <= ShakeTiles * tile * ShakeTiles * tile)
        {
            _shaken = second;
            impact.AddTrauma(Trauma);
        }
    }
}
