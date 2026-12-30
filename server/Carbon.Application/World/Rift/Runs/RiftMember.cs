// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>One member of a rift run. Touched only under the rift world's lock.</summary>
internal sealed class RiftMember(Guid characterId, string name)
{
    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    /// <summary>The member's connection, or 0 while disconnected.</summary>
    public ulong ConnectionId { get; set; }

    /// <summary>Whether the member is out of the run for good.</summary>
    public bool IsGone { get; set; }

    /// <summary>Why the run removed the member; <see cref="RiftEndReason.None"/> while in it, or if never brought in.</summary>
    public RiftEndReason GoneReason { get; set; }

    /// <summary>Set by a leave; the rift step removes the member.</summary>
    public bool IsLeaving { get; set; }

    /// <summary>Tick the member was first found missing, or 0.</summary>
    public ulong AbsentSinceTick { get; set; }

    /// <summary>Tick the fallen member stands up again, or 0.</summary>
    public ulong RespawnTick { get; set; }

    /// <summary>Health after the last rift step, to judge heals; negative when unknown.</summary>
    public float LastHealth { get; set; } = -1f;

    /// <summary>What the won run gave them; told when they go home.</summary>
    public RiftReward Reward { get; set; }

    public RiftStatusSnapshot LastSent { get; set; }
}
