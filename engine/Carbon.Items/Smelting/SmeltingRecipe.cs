// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Smelting;

/// <summary>
/// One furnace recipe, resolved to item ids (ADR-053): <see cref="InputQty"/> of <see cref="InputItemId"/> become
/// <see cref="OutputQty"/> of <see cref="OutputItemId"/> after <see cref="SmeltSeconds"/>, burning
/// <see cref="FuelSmelts"/> smelts of fuel and, when <see cref="FluxItemId"/> is set, one unit of flux taken from
/// the fuel slot when the smelt completes.
/// </summary>
/// <param name="RecipeId">The <c>recipes.json</c> id.</param>
/// <param name="InputItemId">The ore (or other input) item id.</param>
/// <param name="InputQty">Input units one smelt takes.</param>
/// <param name="OutputItemId">The ingot (or other output) item id.</param>
/// <param name="OutputQty">Output units one smelt makes.</param>
/// <param name="SmeltSeconds">Seconds one smelt takes.</param>
/// <param name="FuelSmelts">Smelts of fuel one smelt burns.</param>
/// <param name="FluxItemId">Item taken from the fuel slot as flux (0 when none).</param>
/// <param name="FluxQty">Flux units one smelt takes.</param>
/// <param name="OutputMaxStack">Stack size of the output item: the output slot never holds more.</param>
public readonly record struct SmeltingRecipe(
    uint RecipeId,
    ushort InputItemId,
    ushort InputQty,
    ushort OutputItemId,
    ushort OutputQty,
    float SmeltSeconds,
    ushort FuelSmelts,
    ushort FluxItemId,
    ushort FluxQty,
    ushort OutputMaxStack)
{
    /// <summary>Gets the ticks one smelt takes at <paramref name="tickRate"/> ticks per second (at least one).</summary>
    /// <param name="tickRate">World ticks per second.</param>
    /// <returns>The smelt duration in ticks.</returns>
    public ushort SmeltTicks(ushort tickRate) => (ushort)System.Math.Clamp((int)System.MathF.Round(this.SmeltSeconds * tickRate), 1, ushort.MaxValue);
}
