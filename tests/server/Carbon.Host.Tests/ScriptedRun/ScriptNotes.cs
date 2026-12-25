// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>What a scene writes about a bag and about the chunk rows the store holds.</summary>
internal static class ScriptNotes
{
    public static void Bag(TranscriptSink text, AuthoritativeWorld world, ulong who)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        bool found = world.TryGetInventorySnapshot(who, slots);
        text.Note("bag", who, found, slots.Where(s => !s.Slot.IsEmpty).ToArray());
    }

    public static async Task RowsAsync(TranscriptSink text, PersistenceStores stores)
    {
        foreach (ChunkDeltaRecord row in (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(false)).OrderBy(r => r.ChunkY).ThenBy(r => r.ChunkX))
        {
            text.Note("chunk row", row.ChunkX, row.ChunkY, row.Revision, row.GeneratorVersion, Convert.ToHexString(row.Payload));
        }
    }
}
