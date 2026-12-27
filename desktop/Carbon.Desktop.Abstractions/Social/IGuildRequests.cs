// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>What the player asks about a guild (ADR-060). Each answers <see langword="true"/> when the request was sent.</summary>
public interface IGuildRequests
{
    /// <summary>Founds a guild.</summary>
    bool TryFound(string guildName, string guildTag);

    /// <summary>Invites a player.</summary>
    bool TryInvite(string targetName);

    /// <summary>Leaves the guild.</summary>
    bool TryLeave();

    /// <summary>Removes a member.</summary>
    bool TryKick(string targetName);

    /// <summary>Makes a member an officer.</summary>
    bool TryPromote(string targetName);

    /// <summary>Makes an officer a member.</summary>
    bool TryDemote(string targetName);

    /// <summary>Hands the lead to a member.</summary>
    bool TryHandOverLead(string targetName);

    /// <summary>Closes the guild.</summary>
    bool TryDisband();

    /// <summary>Changes the guild notice (ADR-066); empty clears it.</summary>
    bool TrySetNotice(string notice);

    /// <summary>Asks to join a guild (ADR-066).</summary>
    bool TryApply(string guildTag);

    /// <summary>Withdraws an application.</summary>
    bool TryCancelApplication(string guildTag);

    /// <summary>Takes an applicant in.</summary>
    bool TryAcceptApplication(string targetName);

    /// <summary>Turns an applicant down.</summary>
    bool TryDeclineApplication(string targetName);
}
