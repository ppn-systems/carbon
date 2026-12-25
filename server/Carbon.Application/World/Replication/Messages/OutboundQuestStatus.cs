// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.Application.World.Replication.Messages;

/// <summary>A player's quest state to push (ADR-107).</summary>
internal readonly record struct OutboundQuestStatus(ulong ConnectionId, CharacterQuest Quest);
