// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using Carbon.Maps.Data;
using Carbon.Maps.Rift;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>Which run holds which zone, and where its rooms are. Call under the rift world's lock.</summary>
internal sealed class RiftRuns(float tileSize)
{
    private readonly RiftRun?[] _runs = new RiftRun?[RiftArenaLayout.ZoneCount];

    // What runs, so that a tick never walks the empty zones (ADR-189 D8).
    private readonly List<RiftRun> _underWay = new(RiftArenaLayout.ZoneCount);

    public float TileSize => tileSize;

    /// <summary>Gets how many runs are under way, reserved ones included.</summary>
    public int Count => _underWay.Count;

    /// <summary>Gets the run in a zone, or <see langword="null"/>.</summary>
    public RiftRun? this[int zone] => _runs[zone];

    /// <summary>Gets a run under way. Walk backwards when the walk can end one.</summary>
    public RiftRun At(int index) => _underWay[index];

    /// <summary>Gets where the member of a seat enters a room of a zone: the middle of their tile.</summary>
    public Vector2 EntryOf(int zone, int room, int seat)
    {
        (int x, int y) = RiftArenaLayout.GetEntryTile(zone, room, seat);
        return TileSpace.Middle(x, y, tileSize);
    }

    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use.</returns>
    public int TryReserve(RiftGroup group, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members)
    {
        for (int zone = 0; zone < _runs.Length; zone++)
        {
            if (_runs[zone] is null)
            {
                RiftMember[] seats = new RiftMember[members.Count];
                for (int i = 0; i < seats.Length; i++)
                {
                    seats[i] = new RiftMember(members[i].Id, members[i].Name);
                }

                _runs[zone] = new RiftRun(group, zone, tier, first, second, seats);
                _underWay.Add(_runs[zone]!);
                return zone;
            }
        }

        return -1;
    }

    /// <summary>Gets whether the run still held its zone, which is free now.</summary>
    public bool Free(RiftRun run)
    {
        if (_runs[run.Zone] != run)
        {
            return false;
        }

        _runs[run.Zone] = null;
        _ = _underWay.Remove(run);
        return true;
    }

    /// <summary>Gets the run and seat the character still belongs to.</summary>
    public RiftMember? FindMember(Guid characterId, out RiftRun? found)
    {
        foreach (RiftRun run in _underWay)
        {
            foreach (RiftMember member in run.Members)
            {
                if (member.CharacterId == characterId && !member.IsGone)
                {
                    found = run;
                    return member;
                }
            }
        }

        found = null;
        return null;
    }

    /// <summary>Notes on which connection each member of the run is here, 0 for those who are not.</summary>
    public static void ReadConnections(RiftRun run, PlayerRegistry players)
    {
        foreach (RiftMember member in run.Members)
        {
            member.ConnectionId = 0UL;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            foreach (RiftMember member in run.Members)
            {
                if (member.CharacterId == kvp.Value.SourceCharacter.Id)
                {
                    member.ConnectionId = kvp.Key;
                }
            }
        }
    }

    public bool TryGetRoomAt(Vector2 position, out int zone, out int room) =>
        RiftArenaLayout.TryGetRoom(TileSpace.TileOf(position.X, tileSize), TileSpace.TileOf(position.Y, tileSize), out zone, out room);
}
