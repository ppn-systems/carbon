// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Smelting;

/// <summary>The three slots of a furnace (ADR-053). Values are stable on the wire.</summary>
public enum FurnaceSlot : byte
{
    /// <summary>The ore (or other smeltable) stack.</summary>
    Input = 0,

    /// <summary>The fuel stack.</summary>
    Fuel = 1,

    /// <summary>The smelted ingots; players can only take from it.</summary>
    Output = 2,
}
