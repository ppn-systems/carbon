// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Furnaces;

/// <summary>
/// What one placed furnace holds and how far its current smelt has come (ADR-053): an input stack, a fuel stack, an
/// output stack, the fuel already burned and not yet spent, and the progress of the smelt in ticks. Item ids are
/// catalog ids; the rules that advance it live in <c>Carbon.Items.Smelting.FurnaceSmelter</c>. Persisted with the
/// chunk the furnace stands in (<see cref="Streaming.Changes.ChunkContents.Furnaces"/>), keyed by the furnace tile.
/// </summary>
public struct FurnaceState
{
    /// <summary>Gets or sets the item id in the input slot (0 when empty).</summary>
    public ushort InputItemId { get; set; }

    /// <summary>Gets or sets the quantity in the input slot.</summary>
    public ushort InputCount { get; set; }

    /// <summary>Gets or sets the item id in the fuel slot (0 when empty).</summary>
    public ushort FuelItemId { get; set; }

    /// <summary>Gets or sets the quantity in the fuel slot.</summary>
    public ushort FuelCount { get; set; }

    /// <summary>Gets or sets the item id in the output slot (0 when empty).</summary>
    public ushort OutputItemId { get; set; }

    /// <summary>Gets or sets the quantity in the output slot.</summary>
    public ushort OutputCount { get; set; }

    /// <summary>Gets or sets the smelts of fuel already burned and not yet spent.</summary>
    public ushort FuelCharge { get; set; }

    /// <summary>Gets or sets the smelts the last burned fuel unit gave (the full flame meter).</summary>
    public ushort FuelChargeMax { get; set; }

    /// <summary>Gets or sets the ticks spent on the current smelt.</summary>
    public ushort ProgressTicks { get; set; }

    /// <summary>Gets or sets a value indicating whether the current smelt's fuel is paid and it is burning.</summary>
    public bool IsSmelting { get; set; }

    /// <summary>Gets a value indicating whether every slot is empty and nothing is burning or stored.</summary>
    public readonly bool IsEmpty =>
        this.InputCount == 0 && this.FuelCount == 0 && this.OutputCount == 0 && this.FuelCharge == 0 && !this.IsSmelting;
}
