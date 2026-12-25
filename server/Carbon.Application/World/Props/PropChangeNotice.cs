// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World.Props;

/// <summary>Tells those who see a tile what the prop on it is now. Called only under the world lock.</summary>
internal sealed class PropChangeNotice
{
    private readonly OutboundTickBuffer _outbound;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;

    /// <summary>Initializes a new instance of the <see cref="PropChangeNotice"/> class.</summary>
    /// <param name="outbound">Takes the change.</param>
    /// <param name="appendTileRecipients">Gathers who sees a tile.</param>
    public PropChangeNotice(OutboundTickBuffer outbound, Func<int, int, (int Offset, int Count)> appendTileRecipients)
    {
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _appendTileRecipients = appendTileRecipients ?? throw new ArgumentNullException(nameof(appendTileRecipients));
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
