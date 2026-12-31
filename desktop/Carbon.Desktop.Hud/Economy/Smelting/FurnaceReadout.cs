// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;

namespace Carbon.Desktop.Hud.Economy.Smelting;

/// <summary>What the furnace window reads off the server's <see cref="FurnaceView"/> between two pushes.</summary>
internal static class FurnaceReadout
{
    /// <summary>
    /// Gets the flame meter in [0, 1]: the burned fuel not yet spent, draining while a smelt burns by that recipe's fuel
    /// cost (a starfall ingot burns 4 units, a copper ingot 1), so higher-tier ore visibly eats more fuel.
    /// </summary>
    public static float FlameShare(FurnaceView furnace, SmeltingTable table, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        ArgumentNullException.ThrowIfNull(table);
        if (furnace.FuelChargeMax == 0)
        {
            return 0f;
        }

        float charge = furnace.FuelCharge;
        if (furnace.IsLit && table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe))
        {
            charge -= recipe.FuelSmelts * furnace.ProgressAt(now);
        }

        return Math.Clamp(charge / furnace.FuelChargeMax, 0f, 1f);
    }

    /// <summary>Gets the whole seconds left on the current smelt, or -1 when nothing smelts.</summary>
    public static int SecondsLeft(FurnaceView furnace, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        return !furnace.IsLit || furnace.SmeltSeconds <= 0f
            ? -1
            : (int)MathF.Ceiling(furnace.SmeltSeconds * (1f - furnace.ProgressAt(now)));
    }

    /// <summary>
    /// Gets why the furnace does not work (a text key), mirroring the order the server's <see cref="FurnaceSmelter"/>
    /// checks in; <see langword="null"/> while it is lit or has all it needs.
    /// </summary>
    public static string? StoppedKey(FurnaceView furnace, SmeltingTable table)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        ArgumentNullException.ThrowIfNull(table);
        if (furnace.IsLit)
        {
            return null;
        }

        if (furnace.InputCount == 0 ||
            !table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe) ||
            furnace.InputCount < recipe.InputQty)
        {
            return "furnace.stopped.no_ore";
        }

        if (furnace.OutputCount > 0 && furnace.OutputItemId != recipe.OutputItemId)
        {
            return "furnace.stopped.output_other";
        }

        if (furnace.OutputCount + recipe.OutputQty > recipe.OutputMaxStack)
        {
            return "furnace.stopped.output_full";
        }

        int fuel = furnace.FuelCharge + (furnace.FuelCount * table.FuelSmeltsOf(furnace.FuelItemId));
        return fuel < recipe.FuelSmelts ? "furnace.stopped.no_fuel" : null;
    }
}
