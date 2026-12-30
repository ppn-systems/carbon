// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.WorldBoss;

/// <summary>The lines a turn says to every world, gathered on the tick and sent after it.</summary>
internal sealed class WorldBossAnnouncements(
    Lock gate, PlayerRegistry players, NoticeBoard notices, Late<Action<SystemNoticeKind, string[]>> everyWorld)
{
    private readonly List<(SystemNoticeKind Kind, string[] Args)> _waiting = new(2);
    private readonly List<(ulong Connection, SystemNoticeKind Kind, string[] Args)> _toOne = new(2);

    /// <summary>Call under the world lock.</summary>
    public void Add(SystemNoticeKind kind, string[] args) => _waiting.Add((kind, args));

    /// <summary>A line for one player, sent with the others after the tick. Call under the world lock.</summary>
    public void Tell(ulong connectionId, SystemNoticeKind kind, params string[] args) => _toOne.Add((connectionId, kind, args));

    // After the tick, outside the lock: a line to every world takes their locks.
    public void Dispatch()
    {
        for (int i = 0; i < _toOne.Count; i++)
        {
            (ulong connection, SystemNoticeKind kind, string[] args) = _toOne[i];
            notices.Service?.Notify(connection, kind, args);
        }

        _toOne.Clear();
        if (_waiting.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _waiting.Count; i++)
        {
            (SystemNoticeKind kind, string[] args) = _waiting[i];
            if (everyWorld.OrNull is { } everyone)
            {
                everyone(kind, args);
                continue;
            }

            List<ulong> here = [];
            lock (gate)
            {
                foreach (KeyValuePair<ulong, PlayerState> pair in players)
                {
                    here.Add(pair.Key);
                }
            }

            for (int c = 0; c < here.Count; c++)
            {
                notices.Service?.Notify(here[c], kind, args);
            }
        }

        _waiting.Clear();
    }
}
