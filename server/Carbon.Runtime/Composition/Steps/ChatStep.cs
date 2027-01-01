// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Chat;
using Carbon.Application.Chat.Moderation;
using Carbon.Runtime.Composition.Parts;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds chat.</summary>
internal static class ChatStep
{
    /// <summary>Creates chat over the worlds' sinks.</summary>
    public static ServerChat Create(ServerContent content, ServerStores stores, ServerWorlds worlds, ILogger logger)
    {
        // ADR-058: chat routes outside the world lock; the world answers Nearby lookups on its tick and feeds the roster.
        ChatEvidenceLog evidence = new();
        ChatParts chat = new(
            content.ChatRules,
            worlds.Wire.Sinks.Chat,
            stores.Database.ChatModeration,
            logger: logger,
            fees: worlds.Directory.SendersChat,
            evidence: evidence);
        return new ServerChat(chat, evidence);
    }
}
