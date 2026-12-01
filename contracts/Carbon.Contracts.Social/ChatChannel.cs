// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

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

    /// <summary>The sender's guild (disabled until guilds exist).</summary>
    Guild = 4,

    /// <summary>Server notices; players cannot send on it.</summary>
    System = 5,
}
