// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.Chat;

/// <summary>Chat channel of a line (ADR-058).</summary>
public enum ChatChannel : byte
{
    /// <summary>No channel (invalid on the wire).</summary>
    None = 0,

    /// <summary>Every player online, in every world zone.</summary>
    World = 1,

    /// <summary>Players within the nearby radius of the sender, in the sender's zone.</summary>
    Nearby = 2,

    /// <summary>One player, addressed by character name.</summary>
    Whisper = 3,

    /// <summary>The sender's guild members online (ADR-060).</summary>
    Guild = 4,

    /// <summary>Server notices; players cannot send on it.</summary>
    System = 5,

    /// <summary>The sender's party members online (ADR-101).</summary>
    Party = 6,
}
