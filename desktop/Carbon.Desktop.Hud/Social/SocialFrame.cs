// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.Desktop.Hud.Social;

/// <summary>What a page of the social window reads: the server's snapshot, what the player chose, and the pointer.</summary>
internal readonly record struct SocialFrame(
    ISocialSession Social,
    SocialModalState State,
    ChatPanelState Chat,
    SocialPointer Pointer,
    IChatSession? ChatSession,
    string SelfName,
    long Balance,
    DateTimeOffset NowUtc,
    double Seconds)
{
    public SocialSnapshot Snapshot => this.Social.Snapshot;
}
