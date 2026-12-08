// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>Wire limits of the chat packets (ADR-058), shared so the client stops typing where the server cuts.</summary>
public static class ChatLimits
{
    /// <summary>Longest chat line, in UTF-16 code units after cleaning.</summary>
    public const int MaxTextLength = 160;

    /// <summary>Longest character name a whisper or block may address.</summary>
    public const int MaxNameLength = 20;

    /// <summary>Most arguments a <see cref="S2C.SystemNotice"/> carries.</summary>
    public const int MaxNoticeArgs = 4;

    /// <summary>Longest single system notice argument (an announcement is the longest).</summary>
    public const int MaxNoticeArgLength = 200;

    /// <summary>Longest raw slash command line sent to the server (ADR-065).</summary>
    public const int MaxCommandLength = 256;
}
