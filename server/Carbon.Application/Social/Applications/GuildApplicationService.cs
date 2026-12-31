// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>Hands what is asked about applications to its use case.</summary>
internal sealed class GuildApplicationService(
    GuildApplicationFiling filing,
    GuildApplicationCancelling cancelling,
    GuildApplicationAccepting accepting,
    GuildApplicationDeclining declining) : IGuildApplicationService
{
    public ValueTask ApplyAsync(ulong connectionId, string guildTag) => filing.ApplyAsync(connectionId, guildTag);

    public ValueTask CancelAsync(ulong connectionId, string guildTag) => cancelling.CancelAsync(connectionId, guildTag);

    public ValueTask AcceptAsync(ulong connectionId, string targetName) => accepting.AcceptAsync(connectionId, targetName);

    public ValueTask DeclineAsync(ulong connectionId, string targetName) => declining.DeclineAsync(connectionId, targetName);
}
