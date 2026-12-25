// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.War;

/// <summary>What a request about a guild war comes to when it may be made.</summary>
public enum GuildWarStep
{
    /// <summary>It may not be made.</summary>
    None,

    /// <summary>Declare a war.</summary>
    Challenge,

    /// <summary>Accept the open challenge.</summary>
    Accept,

    /// <summary>Decline the open challenge.</summary>
    Decline,

    /// <summary>Take the own challenge back.</summary>
    Withdraw,

    /// <summary>Sign up to fight.</summary>
    SignUp,

    /// <summary>Take the own name off the list.</summary>
    SignOff,
}
