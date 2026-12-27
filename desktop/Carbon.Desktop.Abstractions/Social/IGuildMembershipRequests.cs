// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>What a player asks about who is in a guild and at which rank (ADR-060).</summary>
public interface IGuildMembershipRequests
{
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
}
