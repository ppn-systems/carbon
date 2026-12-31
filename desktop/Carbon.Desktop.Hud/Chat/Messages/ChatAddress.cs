// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>Where a typed line goes: the channel, the whisper target and who a reply answers.</summary>
internal sealed class ChatAddress
{
    /// <summary>Gets the channel the input line sends on.</summary>
    public ChatChannel Channel { get; private set; } = ChatChannel.Nearby;

    /// <summary>Gets the whisper target of the input line.</summary>
    public string WhisperTarget { get; private set; } = string.Empty;

    /// <summary>Gets who a reply goes to: the other side of the newest whisper, received or sent. Empty before the first.</summary>
    public string ReplyTarget { get; private set; } = string.Empty;

    /// <summary>
    /// Gets <see cref="ReplyTarget"/> as it was when the input line opened: <c>/r</c> answers it, so a whisper arriving
    /// while the player types does not move the line to somebody else.
    /// </summary>
    public string TypingReplyTarget { get; private set; } = string.Empty;

    /// <summary>Sends on <paramref name="channel"/>; the whisper target stays.</summary>
    public void Use(ChatChannel channel) => this.Channel = channel;

    /// <summary>Whispers to <paramref name="name"/>.</summary>
    public void WhisperTo(string name)
    {
        this.WhisperTarget = name ?? string.Empty;
        this.Channel = ChatChannel.Whisper;
    }

    /// <summary>Follows the tab a player turns to: it names the channel of the input line, or aims it at a whisper.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="typing">Whether the input line is open.</param>
    /// <param name="holdsPrivateDraft">Whether words of a whisper are typed: they stay a whisper.</param>
    public void Follow(ChatTab tab, bool typing, bool holdsPrivateDraft)
    {
        if (holdsPrivateDraft)
        {
            return;
        }

        if (tab is ChatTab.World or ChatTab.Nearby or ChatTab.Guild)
        {
            this.Channel = (ChatChannel)(byte)tab;
        }
        else if (tab == ChatTab.Whisper)
        {
            this.AimAtWhisper(typing);
        }
    }

    /// <summary>Turns to whisper, at the reply target when there is one.</summary>
    /// <param name="typing">Whether the input line is open: a target already being typed to does not move.</param>
    public void AimAtWhisper(bool typing)
    {
        if (typing && this.Channel == ChatChannel.Whisper && this.WhisperTarget.Length > 0)
        {
            return;
        }

        this.Channel = ChatChannel.Whisper;
        if (this.ReplyTarget.Length > 0)
        {
            this.WhisperTarget = this.ReplyTarget;
        }
    }

    /// <summary>Remembers the other side of a whisper as the one to reply to.</summary>
    /// <param name="name">The sender of a received whisper, or the recipient of a sent one.</param>
    public void NoteWhisper(string name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            this.ReplyTarget = name;
        }
    }

    /// <summary>Holds the reply target while a line is typed.</summary>
    public void HoldReplyTarget() => this.TypingReplyTarget = this.ReplyTarget;
}
