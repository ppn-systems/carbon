// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World.Props;

/// <summary>Tells those who see a tile what the prop on it is now. Called only under the world lock.</summary>
internal sealed class PropChangeNotice
{
    private readonly OutboundTickBuffer _outbound;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;
    private readonly Action<int, int> _markTileDirty;

    /// <summary>Initializes a new instance of the <see cref="PropChangeNotice"/> class.</summary>
    /// <param name="outbound">Takes the change.</param>
    /// <param name="appendTileRecipients">Gathers who sees a tile.</param>
    /// <param name="markTileDirty">Marks a tile's chunk for the save.</param>
    public PropChangeNotice(OutboundTickBuffer outbound, Func<int, int, (int Offset, int Count)> appendTileRecipients, Action<int, int> markTileDirty)
    {
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _appendTileRecipients = appendTileRecipients ?? throw new ArgumentNullException(nameof(appendTileRecipients));
        _markTileDirty = markTileDirty ?? throw new ArgumentNullException(nameof(markTileDirty));
    }

    /// <summary>Marks the chunk of a tile for the save, for a change nobody is told of.</summary>
    public void MarkDirty(int tileX, int tileY) => _markTileDirty(tileX, tileY);

    /// <summary>Marks a changed prop for the save and tells those who see it.</summary>
    public void Changed(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage)
    {
        _markTileDirty(tileX, tileY);
        this.Tell(tileX, tileY, durability, isDestroyed, stage);
    }

    /// <summary>Queues the prop's state for those who see the tile; nothing when nobody does.</summary>
    public void Tell(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage)
    {
        (int offset, int count) = _appendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.PropChanges.Add(new OutboundPropChange(offset, count, tileX, tileY, durability, isDestroyed, stage));
        }
    }
}
