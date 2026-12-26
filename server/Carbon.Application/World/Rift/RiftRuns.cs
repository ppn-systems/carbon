// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Maps.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>Which run holds which zone, and where its rooms are. Call under the rift world's lock.</summary>
internal sealed class RiftRuns(float tileSize)
{
    private readonly RiftRun?[] _runs = new RiftRun?[RiftArenaLayout.ZoneCount];

    public float TileSize => tileSize;

    public int Count => _runs.Length;

    public RiftRun? this[int zone] => _runs[zone];

    /// <summary>Gets where the member of a seat enters a room of a zone: the middle of their tile.</summary>
    public Vector2 EntryOf(int zone, int room, int seat)
    {
        (int x, int y) = RiftArenaLayout.GetEntryTile(zone, room, seat);
        return new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
    }

    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use.</returns>
    public int TryReserve(long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members)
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

                _runs[zone] = new RiftRun(partyId, zone, tier, first, second, seats);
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
        return true;
    }

    /// <summary>Gets the run and seat the character still belongs to.</summary>
    public RiftMember? FindMember(Guid characterId, out RiftRun? found)
    {
        for (int zone = 0; zone < _runs.Length; zone++)
        {
            if (_runs[zone] is not { } run)
            {
                continue;
            }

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
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize), out zone, out room);
}
