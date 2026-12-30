// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Activities;

/// <summary>What a player asks of the rift.</summary>
public interface IWorldRiftService
{
    /// <summary>Answers with the player's record and the offer it holds, at the Rift Keeper (ADR-106).</summary>
    ValueTask<RiftStatusSnapshot> ViewRiftAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>Offers the party a rift of one tier.</summary>
    ValueTask<RiftStatusSnapshot> OpenRiftAsync(ulong connectionId, ulong npcNetworkId, byte tier);

    /// <summary>Accepts or declines the offer the player's party holds.</summary>
    ValueTask<RiftStatusSnapshot> AnswerRiftAsync(ulong connectionId, bool accept);

    /// <summary>Takes the player out of its rift.</summary>
    ValueTask<RiftStatusSnapshot> LeaveRiftAsync(ulong connectionId);
}
