// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Threat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Props;
using Carbon.Creatures;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// The packs of the motherlodes (ADR-194 D9): told when a stage breaks, out half a second later from the dark places of
/// the lode that lie far enough from every player, and after the one whose blow woke them. Call under the world lock.
/// </summary>
internal sealed class MotherlodePacks(
    WorldSimulation simulation, ChunkWorld2D chunkWorld, CreatureSystems creatures, TilePresence presence, IWorldClock clock, ushort tickRate)
{
    /// <summary>No monster of a pack comes out nearer to a player than this, in tiles.</summary>
    public const int FromPlayersTiles = 11;

    private const int MostPlaces = 8;

    private readonly List<MotherlodeCall> _calls = [];

    /// <summary>Has a pack for <paramref name="players"/> come out of the dark round the lode on a tile.</summary>
    public void Call(int tileX, int tileY, int players, Entity quarry)
    {
        MotherlodePackConfig config = creatures.Spawner.MotherlodePack;
        ulong wait = (ulong)MathF.Ceiling(config.WarningSeconds * tickRate);
        _calls.Add(new MotherlodeCall(clock.CurrentTick + wait, tileX, tileY, config.SizeFor(players), quarry));
    }

    /// <summary>Brings out the packs whose warning has passed.</summary>
    public void StepLocked()
    {
        for (int i = _calls.Count - 1; i >= 0; i--)
        {
            MotherlodeCall call = _calls[i];
            if (call.DueTick <= clock.CurrentTick)
            {
                _calls.RemoveAt(i);
                this.BringOut(in call);
            }
        }
    }

    private void BringOut(in MotherlodeCall call)
    {
        if (chunkWorld.Generator is not ICavernPocketSites sites ||
            !MotherlodeSites.TryGetAt(sites, call.TileX, call.TileY, out MotherlodeSite? site))
        {
            return;
        }

        float tile = chunkWorld.TileSize;
        Span<Vector2> places = stackalloc Vector2[MostPlaces];
        ReadOnlySpan<(int X, int Y)> mouths = site.Mouths.Span;
        int count = 0;
        for (int i = 0; i < mouths.Length && count < places.Length; i++)
        {
            if (!presence.IsNear(mouths[i].X, mouths[i].Y, FromPlayersTiles))
            {
                places[count++] = new Vector2((mouths[i].X + 0.5f) * tile, (mouths[i].Y + 0.5f) * tile);
            }
        }

        Span<Entity> called = stackalloc Entity[call.Size];
        int came = creatures.Spawner.CallPack(simulation, places[..count], clock.CurrentTick, called);
        Entity quarry = simulation.Entities.IsAlive(call.Quarry) ? call.Quarry : Entity.Null;
        for (int i = 0; i < came; i++)
        {
            FightJoining.Join(simulation.Entities, called[i], quarry);
        }
    }
}
