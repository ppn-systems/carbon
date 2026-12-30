// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Furnaces;

namespace Carbon.Items.Smelting;

/// <summary>
/// Advances one furnace by one world tick (ADR-053). Pure and allocation-free: the world calls it on its tick for every
/// active furnace. A smelt starts when the input holds enough of a smeltable item, the output has room and enough fuel
/// is burning (fuel units are burned from the fuel slot until the charge covers the smelt). It completes after the
/// recipe's smelt time, spending the input and the fuel charge. Taking
/// the input out stops the smelt without losing the burned charge; a full output pauses it without losing anything.
/// </summary>
public static class FurnaceSmelter
{
    /// <summary>Advances <paramref name="furnace"/> by one tick.</summary>
    /// <param name="furnace">The furnace contents, updated in place.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <returns>What the tick did.</returns>
    public static FurnaceStep Advance(ref FurnaceState furnace, SmeltingTable table, ushort tickRate)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (furnace.InputCount == 0 ||
            !table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe) ||
            furnace.InputCount < recipe.InputQty)
        {
            furnace.IsSmelting = false;
            furnace.ProgressTicks = 0;
            return FurnaceStep.Idle;
        }

        if (furnace.OutputCount > 0 &&
            (furnace.OutputItemId != recipe.OutputItemId || furnace.OutputCount + recipe.OutputQty > recipe.OutputMaxStack))
        {
            return FurnaceStep.OutputBlocked;
        }

        if (!furnace.IsSmelting)
        {
            if (!TryBurnFuel(ref furnace, table, recipe.FuelSmelts))
            {
                return FurnaceStep.NoFuel;
            }

            furnace.IsSmelting = true;
            furnace.ProgressTicks = 0;
        }

        ushort smeltTicks = recipe.SmeltTicks(tickRate);
        if (furnace.ProgressTicks < smeltTicks)
        {
            furnace.ProgressTicks++;
        }

        if (furnace.ProgressTicks < smeltTicks)
        {
            return FurnaceStep.Smelting;
        }

        furnace.FuelCharge -= Math.Min(furnace.FuelCharge, recipe.FuelSmelts);
        furnace.InputCount -= recipe.InputQty;
        if (furnace.InputCount == 0)
        {
            furnace.InputItemId = 0;
        }

        furnace.OutputItemId = recipe.OutputItemId;
        furnace.OutputCount += recipe.OutputQty;
        furnace.IsSmelting = false;
        furnace.ProgressTicks = 0;
        return FurnaceStep.Produced;
    }

    /// <summary>
    /// Advances <paramref name="furnace"/> by <paramref name="ticks"/> ticks at once, to the same state as that many calls
    /// of <see cref="Advance"/>: it goes from smelt to smelt, and stops where the furnace would go out (ADR-200 D9).
    /// </summary>
    /// <param name="furnace">The furnace contents, updated in place.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="ticks">The ticks that passed.</param>
    public static void Pass(ref FurnaceState furnace, SmeltingTable table, ushort tickRate, long ticks)
    {
        ArgumentNullException.ThrowIfNull(table);
        while (ticks > 0)
        {
            FurnaceStep step = Advance(ref furnace, table, tickRate);
            if (step is not (FurnaceStep.Smelting or FurnaceStep.Produced))
            {
                return;
            }

            ticks--;
            if (step is FurnaceStep.Smelting && table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe))
            {
                // All but the last tick of this smelt, which the next call makes.
                long jump = Math.Clamp(recipe.SmeltTicks(tickRate) - furnace.ProgressTicks - 1L, 0L, ticks);
                furnace.ProgressTicks += (ushort)jump;
                ticks -= jump;
            }
        }
    }

    /// <summary>Gets whether <paramref name="furnace"/> has what it needs to start or continue a smelt this tick.</summary>
    /// <param name="furnace">The furnace contents.</param>
    /// <param name="table">The furnace recipes and fuels.</param>
    /// <returns><see langword="true"/> when an <see cref="Advance"/> would make progress.</returns>
    public static bool CanProgress(in FurnaceState furnace, SmeltingTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        FurnaceState probe = furnace;
        FurnaceStep step = Advance(ref probe, table, ushort.MaxValue);
        return step is FurnaceStep.Smelting or FurnaceStep.Produced;
    }

    private static bool TryBurnFuel(ref FurnaceState furnace, SmeltingTable table, ushort needed)
    {
        while (furnace.FuelCharge < needed)
        {
            ushort smelts = table.FuelSmeltsOf(furnace.FuelItemId);
            if (smelts == 0 || furnace.FuelCount == 0)
            {
                return false;
            }

            furnace.FuelCount--;
            if (furnace.FuelCount == 0)
            {
                furnace.FuelItemId = 0;
            }

            furnace.FuelCharge = (ushort)Math.Min(ushort.MaxValue, furnace.FuelCharge + smelts);
            furnace.FuelChargeMax = smelts;
        }

        return true;
    }
}
