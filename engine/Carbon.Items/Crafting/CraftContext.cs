// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Crafting;

/// <summary>
/// Crafter state used to validate recipe requirements.
/// </summary>
/// <param name="Station">Station the crafter is currently using (<see cref="CraftingStation.None"/> when hand-crafting).</param>
public readonly record struct CraftContext(CraftingStation Station)
{
    /// <summary>Gets a context that satisfies every requirement (tests).</summary>
    public static CraftContext Unrestricted => new(CraftingStation.None) { IgnoreStation = true };

    /// <summary>Gets a value indicating whether station checks are skipped.</summary>
    public bool IgnoreStation { get; init; }
}
