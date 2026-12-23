// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Application.World;

/// <summary>World boss lines reach every world (ADR-102 D1).</summary>
public sealed partial class WorldDirectory
{
    private void NotifyEveryWorld(SystemNoticeKind kind, string[] args)
    {
        List<ulong> connections = [];
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].CollectConnections(connections);
        }

        for (int i = 0; i < connections.Count; i++)
        {
            this.Notices?.Notify(connections[i], kind, args);
        }
    }
}
