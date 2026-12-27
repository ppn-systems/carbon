// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Social.Membership;

/// <summary>Which change of membership runs, as far as it decides whether the guild would be left empty.</summary>
internal enum MembershipChange
{
    /// <summary>A change that removes no last member.</summary>
    Other = 0,

    /// <summary>The sender leaves.</summary>
    Leave = 1,

    /// <summary>The guild is closed.</summary>
    Disband = 2,
}
