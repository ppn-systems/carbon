// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>Changes of membership and rank (ADR-060). A refusal goes back as a system notice.</summary>
public interface IGuildMembershipService
{
    /// <summary>Takes the sender out of the guild.</summary>
    ValueTask LeaveAsync(ulong connectionId);

    /// <summary>Removes a member of a lower rank.</summary>
    ValueTask KickAsync(ulong connectionId, string targetName);

    /// <summary>Makes a member an officer.</summary>
    ValueTask PromoteAsync(ulong connectionId, string targetName);

    /// <summary>Makes an officer a member.</summary>
    ValueTask DemoteAsync(ulong connectionId, string targetName);

    /// <summary>Hands the lead to another member.</summary>
    ValueTask HandOverLeadAsync(ulong connectionId, string targetName);

    /// <summary>Closes the guild.</summary>
    ValueTask DisbandAsync(ulong connectionId);
}
