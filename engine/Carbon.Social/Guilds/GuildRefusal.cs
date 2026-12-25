// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Social.Guilds;

/// <summary>Why a <see cref="Guild"/> did not make a change.</summary>
public enum GuildRefusal : byte
{
    /// <summary>The change was made.</summary>
    None = 0,

    /// <summary>The character who asks, or the one the change is about, is not a member.</summary>
    NotMember = 1,

    /// <summary>The rank does not allow it, or a member asked it of themselves.</summary>
    NotPermitted = 2,

    /// <summary>The character is a member already.</summary>
    AlreadyMember = 3,

    /// <summary>The guild has no seat left.</summary>
    Full = 4,

    /// <summary>The only member wants to leave: the guild ends with them, so it is disbanded instead.</summary>
    LastMember = 5,
}
