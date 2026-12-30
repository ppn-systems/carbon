// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>Applications to join a guild (ADR-066). A refusal goes back as a system notice.</summary>
public interface IGuildApplicationService
{
    /// <summary>Files the sender's application.</summary>
    ValueTask ApplyAsync(ulong connectionId, string guildTag);

    /// <summary>Withdraws the sender's application.</summary>
    ValueTask CancelAsync(ulong connectionId, string guildTag);

    /// <summary>Takes an applicant into the guild.</summary>
    ValueTask AcceptAsync(ulong connectionId, string targetName);

    /// <summary>Turns an applicant down.</summary>
    ValueTask DeclineAsync(ulong connectionId, string targetName);
}
