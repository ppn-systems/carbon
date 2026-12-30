// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Combat.War;
using Carbon.Contracts.Common;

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
