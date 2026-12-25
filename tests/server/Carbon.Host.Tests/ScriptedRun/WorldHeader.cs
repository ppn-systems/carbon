// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What the order of creation decides, at the head of the transcript: the simulation systems of every world in the order a
/// tick runs them, and the network id and archetype of every NPC of the hub.
/// </summary>
internal sealed class WorldHeader(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    public async Task WriteAsync(ICollection<string> marks)
    {
        WorldDirectory directory = TestWorld.CreateDirectory(text, d => d with
        {
            RiftStore = new InMemoryRiftStore(),
            Economy = economy,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(159UL),
            Time = clock,
        });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(false);

        foreach (AuthoritativeWorld world in directory.Worlds.OrderBy(w => w.WorldId, StringComparer.Ordinal))
        {
            text.Note($"systems of {world.WorldId}", world.WorldKind, WorldProbe.Systems(world).Select(s => $"{s.Phase}:{s.GetType().Name}").ToArray());
        }

        foreach (AuthoritativeWorld hub in directory.Worlds.Where(w => w.WorldKind == WorldKind.TownHub).OrderBy(w => w.WorldId, StringComparer.Ordinal))
        {
            foreach ((ulong id, NpcActorProfile actor) in WorldProbe.Actors(hub).Where(a => a.Value.Kind == EntityKind.Npc).OrderBy(a => a.Key))
            {
                text.Note($"npc of {hub.WorldId}", id, actor.ArchetypeId);
            }
        }

        marks.Add("systems of overworld");
        marks.Add("npc of skyhaven");
    }
}
