// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// What the last press led to (ADR-197 D4): the series the server answered it with, told over the anvil from the last blow
/// until the next press, another piece or a closed window. It draws nothing.
/// </summary>
internal sealed class ForgeReceipt(IWorldEconomyView economy)
{
    private int _slot = -1;
    private uint _serial;

    /// <summary>Takes a press on the piece in <paramref name="slot"/>, answered when the serial moves on.</summary>
    public void Press(int slot, uint serial) => (_slot, _serial) = (slot, serial);

    public void Forget() => _slot = -1;

    /// <summary>
    /// Gets the series to tell, or null: the answer of the press is in, the hammer has struck and the piece is still the
    /// one shown (or the one that broke).
    /// </summary>
    /// <param name="context">The window's picture.</param>
    /// <param name="hammering">Whether the hammer still charges.</param>
    /// <param name="broken">Whether the piece that broke is still shown by name.</param>
    public ForgeSeriesView? Read(in ForgeContext context, bool hammering, bool broken)
    {
        if (_slot < 0 || hammering || economy.Forge.ForgeResultSerial == _serial)
        {
            return null;
        }

        return context.Slot == _slot || (broken && context.Slot < 0) ? economy.Forge.LastSeries : null;
    }
}
