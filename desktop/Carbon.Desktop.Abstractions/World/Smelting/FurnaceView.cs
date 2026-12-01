// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World.Smelting;

/// <summary>
/// The furnace the window shows (ADR-053), as the server last pushed it. Between pushes a lit furnace's smelt advances on
/// the client clock: <see cref="ProgressAt"/> extrapolates from <see cref="ReceivedAt"/>.
/// </summary>
/// <param name="TileX">World tile X of the furnace.</param>
/// <param name="TileY">World tile Y of the furnace.</param>
/// <param name="InputItemId">Item id in the input slot (0 when empty).</param>
/// <param name="InputCount">Quantity in the input slot.</param>
/// <param name="FuelItemId">Item id in the fuel slot (0 when empty).</param>
/// <param name="FuelCount">Quantity in the fuel slot.</param>
/// <param name="OutputItemId">Item id in the output slot (0 when empty).</param>
/// <param name="OutputCount">Quantity in the output slot.</param>
/// <param name="FuelCharge">Smelts of fuel burned and not yet spent.</param>
/// <param name="FuelChargeMax">Smelts the last burned fuel unit gave.</param>
/// <param name="ProgressSeconds">Seconds into the current smelt when the push was sent.</param>
/// <param name="SmeltSeconds">Seconds the current smelt takes (0 when the input cannot be smelted).</param>
/// <param name="IsLit">Whether a smelt is burning.</param>
/// <param name="ReceivedAt">Client time the push arrived.</param>
public sealed record FurnaceView(
    int TileX,
    int TileY,
    ushort InputItemId,
    ushort InputCount,
    ushort FuelItemId,
    ushort FuelCount,
    ushort OutputItemId,
    ushort OutputCount,
    ushort FuelCharge,
    ushort FuelChargeMax,
    float ProgressSeconds,
    float SmeltSeconds,
    bool IsLit,
    DateTimeOffset ReceivedAt)
{
    /// <summary>Gets the share of the current smelt done at <paramref name="now"/>, in [0, 1].</summary>
    /// <param name="now">Client time.</param>
    /// <returns>0 when nothing smelts.</returns>
    public float ProgressAt(DateTimeOffset now)
    {
        if (this.SmeltSeconds <= 0f)
        {
            return 0f;
        }

        float seconds = this.ProgressSeconds + (this.IsLit ? (float)Math.Max(0d, (now - this.ReceivedAt).TotalSeconds) : 0f);
        return Math.Clamp(seconds / this.SmeltSeconds, 0f, 1f);
    }

    /// <summary>Gets the flame meter in [0, 1]: the burned fuel not yet spent.</summary>
    public float FuelShare => this.FuelChargeMax == 0 ? 0f : Math.Clamp((float)this.FuelCharge / this.FuelChargeMax, 0f, 1f);
}
