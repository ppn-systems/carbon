// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Furnaces;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The one written form of a furnace's contents, standing or in ruins.</summary>
internal static class FurnaceForm
{
    public const int Size = (9 * 2) + 1;

    public static void Write(ref ChunkWriter writer, in FurnaceState furnace)
    {
        writer.UInt16(furnace.InputItemId);
        writer.UInt16(furnace.InputCount);
        writer.UInt16(furnace.FuelItemId);
        writer.UInt16(furnace.FuelCount);
        writer.UInt16(furnace.OutputItemId);
        writer.UInt16(furnace.OutputCount);
        writer.UInt16(furnace.FuelCharge);
        writer.UInt16(furnace.FuelChargeMax);
        writer.UInt16(furnace.ProgressTicks);
        writer.Bool(furnace.IsSmelting);
    }

    public static FurnaceState Read(ref ChunkReader reader) => new()
    {
        InputItemId = reader.UInt16(),
        InputCount = reader.UInt16(),
        FuelItemId = reader.UInt16(),
        FuelCount = reader.UInt16(),
        OutputItemId = reader.UInt16(),
        OutputCount = reader.UInt16(),
        FuelCharge = reader.UInt16(),
        FuelChargeMax = reader.UInt16(),
        ProgressTicks = reader.UInt16(),
        IsSmelting = reader.Byte() != 0,
    };
}
