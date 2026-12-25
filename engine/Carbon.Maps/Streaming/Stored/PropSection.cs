// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored prop states, with their growth and the ticks left until they come back or grow.</summary>
internal static class PropSection
{
    private const int EntrySize = 2 + 1 + 4 + 4 + 1 + 4 + 2;

    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawPropStates.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, ChunkDelta delta, ulong currentTick)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawPropStates);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            PropDestructibility state = delta.RawPropStates[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)((state.IsDestructible ? 1 : 0) | (state.IsDestroyed ? 2 : 0)));
            writer.Single(state.MaxDurability);
            writer.Single(state.CurrentDurability);
            writer.Byte(state.HarvestTier);
            writer.UInt32(TicksLeft(delta, key, currentTick));
            TreeGrowth growth = delta.GrowthAt(key);
            writer.Byte((byte)growth.Stage);
            writer.Byte((byte)growth.Type);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta, ulong currentTick)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            byte flags = reader.Byte();
            float maxDurability = reader.Single();
            float currentDurability = reader.Single();
            byte harvestTier = reader.Byte();
            uint ticksLeft = reader.UInt32();
            TreeGrowthStage stage = (TreeGrowthStage)reader.Byte();
            MapPropKind type = (MapPropKind)reader.Byte();
            if (stage is not (TreeGrowthStage.Mature or TreeGrowthStage.Stump or TreeGrowthStage.Sapling or TreeGrowthStage.Young))
            {
                throw new FormatException("Chunk delta prop growth stage is unknown.");
            }

            PropDestructibility state = new((flags & 1) != 0, maxDurability, currentDurability, harvestTier, (flags & 2) != 0);
            delta.RawPropStates[key] = state;
            if (stage != TreeGrowthStage.Mature)
            {
                delta.RawPropStages[key] = new TreeGrowth(stage, type);
            }

            if (ticksLeft > 0U && (state.IsDestroyed || stage != TreeGrowthStage.Mature))
            {
                delta.RawPropRespawnTicks[key] = currentTick + ticksLeft;
            }
        }
    }

    private static uint TicksLeft(ChunkDelta delta, int key, ulong currentTick)
    {
        if (!delta.TryGetRespawnTickByIndex(key, out ulong respawnAt))
        {
            return 0U;
        }

        // At least 1: a respawn that is due but not yet processed must not turn permanent on reload.
        ulong left = respawnAt > currentTick ? respawnAt - currentTick : 1UL;
        return (uint)Math.Min(left, uint.MaxValue);
    }
}
