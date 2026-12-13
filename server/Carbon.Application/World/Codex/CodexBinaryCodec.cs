// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Binary persistence codec for <see cref="PlayerCodexState"/> &lt;-&gt; <see cref="CharacterCodexRecord"/> (ADR-079, SRP).
/// </summary>
internal static class CodexBinaryCodec
{
    /// <summary>Serializes <paramref name="state"/> into a compact persistence record.</summary>
    public static CharacterCodexRecord Serialize(Guid characterId, PlayerCodexState state, DateTimeOffset updatedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(state);

        ReadOnlySpan<uint> kills = state.KillsByArchetypeSpan;
        int nonZeroKills = 0;
        for (int i = 0; i < kills.Length; i++)
        {
            if (kills[i] > 0U)
            {
                nonZeroKills++;
            }
        }

        byte[] killsBlob = nonZeroKills == 0 ? [] : new byte[nonZeroKills * 6];
        int kOff = 0;
        for (int i = 0; i < kills.Length; i++)
        {
            uint count = kills[i];
            if (count == 0U)
            {
                continue;
            }

            BinaryPrimitives.WriteUInt16LittleEndian(killsBlob.AsSpan(kOff, 2), (ushort)i);
            BinaryPrimitives.WriteUInt32LittleEndian(killsBlob.AsSpan(kOff + 2, 4), count);
            kOff += 6;
        }

        List<ushort> itemIds = [];
        ReadOnlySpan<ulong> bitWords = state.DiscoveredItemBitsSpan;
        for (int w = 0; w < bitWords.Length; w++)
        {
            ulong bits = bitWords[w];
            while (bits != 0UL)
            {
                int bit = BitOperations.TrailingZeroCount(bits);
                itemIds.Add((ushort)((w << 6) + bit));
                bits &= bits - 1UL;
            }
        }

        if (state.OverflowDiscoveredItems is { } overflow)
        {
            foreach (ushort id in overflow)
            {
                itemIds.Add(id);
            }
        }

        byte[] itemsBlob = itemIds.Count == 0 ? [] : new byte[itemIds.Count * 2];
        for (int i = 0; i < itemIds.Count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(itemsBlob.AsSpan(i * 2, 2), itemIds[i]);
        }

        return new CharacterCodexRecord(
            characterId,
            killsBlob,
            state.DiscoveredBiomeMask,
            itemsBlob,
            state.UnlockedTitleMask,
            state.CosmeticHeadId,
            state.CosmeticChestId,
            state.CosmeticLegsId,
            state.CosmeticFeetId,
            state.EquippedTitleId,
            updatedAtUtc);
    }

    /// <summary>Hydrates <paramref name="destination"/> from a persisted <paramref name="record"/>.</summary>
    public static void DeserializeInto(
        CharacterCodexRecord record,
        PlayerCodexState destination,
        CodexCatalogMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(metadata);

        destination.ResetForHydration(
            record.DiscoveredBiomeMask,
            record.UnlockedTitleMask,
            record.CosmeticHeadId,
            record.CosmeticChestId,
            record.CosmeticLegsId,
            record.CosmeticFeetId,
            record.EquippedTitleId);

        ReadOnlySpan<byte> kills = record.KillsBlob;
        for (int off = 0; off + 6 <= kills.Length; off += 6)
        {
            ushort archetypeId = BinaryPrimitives.ReadUInt16LittleEndian(kills.Slice(off, 2));
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(kills.Slice(off + 2, 4));
            destination.SeedLoadedKill(
                archetypeId,
                count,
                metadata.IsCavern(archetypeId),
                metadata.IsBoss(archetypeId),
                metadata.GetBossBit(archetypeId));
        }

        ReadOnlySpan<byte> items = record.DiscoveredItemsBlob;
        for (int off = 0; off + 2 <= items.Length; off += 2)
        {
            ushort itemId = BinaryPrimitives.ReadUInt16LittleEndian(items.Slice(off, 2));
            _ = destination.TryDiscoverItem(itemId, metadata.IsConsumable(itemId));
        }

        destination.IsDirty = false;
    }
}
