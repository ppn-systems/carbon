// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Notices.S2C;

namespace Carbon.Contracts.Social.Chat;

/// <summary>Wire limits of the chat packets (ADR-058), shared so the client stops typing where the server cuts.</summary>
public static class ChatLimits
{
    /// <summary>Longest chat line, in UTF-16 code units after cleaning.</summary>
    public const int MaxTextLength = 160;

    /// <summary>Longest character name a whisper or block may address.</summary>
    public const int MaxNameLength = CharacterNameLimits.MaxLength;

    /// <summary>Most arguments a <see cref="SystemNoticeEvent"/> carries.</summary>
    public const int MaxNoticeArgs = 4;

    /// <summary>Longest single system notice argument (an announcement is the longest).</summary>
    public const int MaxNoticeArgLength = 200;

    /// <summary>Longest raw slash command line sent to the server (ADR-065).</summary>
    public const int MaxCommandLength = 256;
}
