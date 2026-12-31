// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.Chat.Moderation;

namespace Carbon.Application.Mail;

/// <summary>What the chat rules say about a letter's words (ADR-058).</summary>
/// <param name="Moderation">The block lists and mutes.</param>
/// <param name="MaskedWords">The chat filter's words.</param>
public sealed record MailChatRules(ChatModerationReader Moderation, IReadOnlyList<string> MaskedWords);
