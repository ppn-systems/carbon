// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Persistence;
using Carbon.Maps.Building.Furnaces;

namespace Carbon.Application.World.Smelting;

/// <summary>A furnace that changed: its chunk is saved and those watching it are told (ADR-053 D5, D7).</summary>
internal sealed class FurnaceChanges(FurnaceWatchers watchers, WorldPersistenceFlusher flusher)
{
    private readonly FurnaceWatchers _watchers = watchers ?? throw new ArgumentNullException(nameof(watchers));
    private readonly WorldPersistenceFlusher _flusher = flusher ?? throw new ArgumentNullException(nameof(flusher));

    /// <summary>As <see cref="Publish"/>, for a transfer: the player who made it watches the furnace from now on.</summary>
    public void PublishTransfer(ulong connectionId, int tileX, int tileY, in FurnaceState furnace)
    {
        _watchers.Watch(connectionId, tileX, tileY);
        this.Publish(tileX, tileY, in furnace);
    }

    /// <summary>Saves the chunk of the tile and tells the watchers. Call under the world lock.</summary>
    public void Publish(int tileX, int tileY, in FurnaceState furnace)
    {
        _flusher.MarkTileDirty(tileX, tileY);
        _watchers.Tell(tileX, tileY, in furnace);
    }
}
