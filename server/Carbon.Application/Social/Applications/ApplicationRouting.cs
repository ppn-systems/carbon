// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>Chooses the use case of an application command.</summary>
internal sealed class ApplicationRouting(
    GuildApplicationFiling filing,
    GuildApplicationCancelling cancelling,
    GuildApplicationAccepting accepting,
    GuildApplicationDeclining declining)
{
    public ValueTask HandleAsync(ulong connectionId, GuildAction action, string? targetName, string? guildTag) => action switch
    {
        GuildAction.Apply => filing.ApplyAsync(connectionId, guildTag),
        GuildAction.CancelApplication => cancelling.CancelAsync(connectionId, guildTag),
        GuildAction.AcceptApplication => accepting.AcceptAsync(connectionId, targetName),
        GuildAction.DeclineApplication => declining.DeclineAsync(connectionId, targetName),
        GuildAction.None
        or GuildAction.Create
        or GuildAction.Invite
        or GuildAction.Leave
        or GuildAction.Kick
        or GuildAction.Promote
        or GuildAction.Demote
        or GuildAction.TransferLeader
        or GuildAction.Disband
        or GuildAction.SetNotice => ValueTask.CompletedTask,
        _ => ValueTask.CompletedTask,
    };
}
