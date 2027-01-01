// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Chat;
using Carbon.Application.Chat.Moderation;

namespace Carbon.Hosting.Composition;

/// <summary>Chat and the record of what was said, for reports.</summary>
internal sealed record HostChat(ChatParts Parts, ChatEvidenceLog Evidence);
