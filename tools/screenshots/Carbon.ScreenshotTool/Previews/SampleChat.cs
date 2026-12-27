// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>The system lines the sample chats hold.</summary>
internal static class SampleChat
{
    public static ChatLine Notice(SystemNoticeKind kind, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, Args = args };

    public static ChatLine Offer(SystemNoticeKind kind, uint id, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, Args = args, NoticeId = id };
}
