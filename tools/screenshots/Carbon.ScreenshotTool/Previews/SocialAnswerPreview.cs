// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Notices;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>social-answer</c>: a name no player has was asked as a friend.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SocialAnswerPreview(PreviewSeed seed) : UiPreview
{
    // The window shows only answers that arrive after it was drawn open, so this one comes a few frames later.
    private const int AnswerAfter = 5;

    private bool _shown;
    private int _frames;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (!_shown)
        {
            _shown = true;
            _ = SocialPreview.TryStage(seed, "social");
            seed.Hud.SocialWindow.State.AddFriendInput.SetText("Tuann");
        }
        else if (++_frames == AnswerAfter)
        {
            seed.Hud.State.Chat.Add(SampleChat.Notice(SystemNoticeKind.PlayerNotFound, "Tuann"));
        }

        return null;
    }
}
