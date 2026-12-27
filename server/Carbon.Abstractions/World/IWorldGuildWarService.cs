// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.War;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>Guild war requests (ADR-097), applied on the next world tick. Refusals go to the sender as a status.</summary>
public interface IWorldGuildWarService
{
    /// <summary>Challenges, accepts, declines, signs up or leaves.</summary>
    ValueTask<WorldMutationOutcome> SubmitGuildWarCommandAsync(ulong connectionId, GuildWarAction action, string targetTag);
}
