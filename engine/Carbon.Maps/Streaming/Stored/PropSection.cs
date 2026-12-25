// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored prop states, with their growth and the ticks left until they come back or grow.</summary>
internal static class PropSection
{
    private const int EntrySize = 2 + 1 + 4 + 4 + 1 + 4 + 2;

    public static int SizeOf(PropChanges props) => 2 + (props.StateEntries.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, PropChanges props, ulong currentTick)
    {
        using RentedKeys<int> keys = SortedKeys.Of(props.StateEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            PropDestructibility state = props.StateEntries[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)((state.IsDestructible ? 1 : 0) | (state.IsDestroyed ? 2 : 0)));
            writer.Single(state.MaxDurability);
            writer.Single(state.CurrentDurability);
            writer.Byte(state.HarvestTier);
            writer.UInt32(TicksLeft(props, key, currentTick));
            TreeGrowth growth = props.GrowthAt(key);
            writer.Byte((byte)growth.Stage);
            writer.Byte((byte)growth.Type);
        }
    }

    public static void Read(ref ChunkReader reader, PropChanges props, ulong currentTick)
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
            ulong respawnAt = ticksLeft > 0U ? currentTick + ticksLeft : 0UL;
            props.Restore(key, state, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, type), respawnAt);
        }
    }

    private static uint TicksLeft(PropChanges props, int key, ulong currentTick)
    {
        if (!props.TryGetRespawnTickByIndex(key, out ulong respawnAt))
        {
            return 0U;
        }

        // At least 1: a respawn that is due but not yet processed must not turn permanent on reload.
        ulong left = respawnAt > currentTick ? respawnAt - currentTick : 1UL;
        return (uint)Math.Min(left, uint.MaxValue);
    }
}
