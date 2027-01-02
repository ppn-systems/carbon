// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Chat;
using Carbon.App.Hud.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>bounty-claim</c>: the lines of claimed contracts in chat, the fullest one last.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class BountyClaimPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Add(SampleChat.Notice(SystemNoticeKind.BountyClaimed, "36", "0", "0", "0"));
        chat.Add(SampleChat.Notice(SystemNoticeKind.BountyClaimed, "150", "0", "1", "done"));
        chat.Add(SampleChat.Notice(SystemNoticeKind.BountyClaimed, "3600", "28", "3", "240"));
        chat.SelectTab(ChatTab.System);
        return true;
    }
}
