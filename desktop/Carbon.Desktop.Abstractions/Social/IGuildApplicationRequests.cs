// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>What a player asks about applications to join a guild (ADR-066).</summary>
public interface IGuildApplicationRequests
{
    /// <summary>Asks to join a guild (ADR-066).</summary>
    bool TryApply(string guildTag);

    /// <summary>Withdraws an application.</summary>
    bool TryCancelApplication(string guildTag);

    /// <summary>Takes an applicant in.</summary>
    bool TryAcceptApplication(string targetName);

    /// <summary>Turns an applicant down.</summary>
    bool TryDeclineApplication(string targetName);
}
