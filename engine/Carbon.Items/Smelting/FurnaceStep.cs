// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Smelting;

/// <summary>What one tick did to a furnace (ADR-053).</summary>
public enum FurnaceStep : byte
{
    /// <summary>No input the furnace can smelt: the furnace is out.</summary>
    Idle = 0,

    /// <summary>Smeltable input but no fuel (or no flux) to start the next smelt: the furnace is out.</summary>
    NoFuel = 1,

    /// <summary>The output slot holds another item or would overflow its stack: paused, nothing lost.</summary>
    OutputBlocked = 2,

    /// <summary>A smelt is burning and moved one tick forward.</summary>
    Smelting = 3,

    /// <summary>A smelt finished this tick: input (and flux) spent, output added.</summary>
    Produced = 4,
}
