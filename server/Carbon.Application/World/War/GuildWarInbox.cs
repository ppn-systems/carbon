// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Combat.War;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War;

/// <summary>
/// The requests waiting for the war world's tick. Submitted from network threads; drained under the world's lock, where
/// every refusal is told.
/// </summary>
internal sealed class GuildWarInbox
{
    private readonly WorldCommandQueue _commands = new();
    private readonly GuildWarRequests _requests;
    private readonly GuildWarTelling _telling;
    private readonly WarRecruits _recruits;
    private readonly System.Func<WorldCommand, WorldMutationOutcome> _execute;

    public GuildWarInbox(GuildWarRequests requests, GuildWarTelling telling, WarRecruits recruits)
    {
        _requests = requests;
        _telling = telling;
        _recruits = recruits;
        _execute = this.Execute;
    }

    /// <summary>Queues a request. Call outside every world lock: who signs up is asked about in the world they stand in.</summary>
    public ValueTask<WorldMutationOutcome> SubmitAsync(ulong connectionId, GuildWarAction action, string targetTag) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.GuildWarCommand,
            connectionId,
            0UL,
            new Request(action, targetTag, action == GuildWarAction.SignUp && _recruits.IsUnfit(connectionId)));

    public void FailPending() => _commands.FailAll(OpStatus.Conflict);

    public void DrainLocked() => _commands.Drain(_execute);

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        Request request = (Request)command.Payload!;
        GuildWarResult result = _requests.ApplyLocked(command.ConnectionId, request.Action, request.TargetTag, request.Unfit);
        if (result != GuildWarResult.None)
        {
            _ = _telling.Refuse(command.ConnectionId, result);
        }

        return new WorldMutationOutcome(OpStatus.Ok, (uint)result);
    }

    private sealed record Request(GuildWarAction Action, string TargetTag, bool Unfit);
}
