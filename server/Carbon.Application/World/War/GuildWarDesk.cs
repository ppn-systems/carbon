// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Abstractions.World;
using System;
using System.Threading.Tasks;

namespace Carbon.Application.World.War;

/// <summary>What a guild asks of the war. A server whose war has not opened has none to ask.</summary>
internal sealed class GuildWarDesk(Func<GuildWarService?> war) : IWorldGuildWarService
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitGuildWarCommandAsync(ulong connectionId, GuildWarAction action, string targetTag) =>
        war() is { } open
            ? open.Inbox.SubmitAsync(connectionId, action, targetTag)
            : ValueTask.FromResult(new WorldMutationOutcome(OpStatus.NotFound, 0));
}
