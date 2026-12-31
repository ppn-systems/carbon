// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.Abstractions.World.Sinks.Economy;

/// <summary>Outbound sink for: a player's own place in the quest chain (ADR-107).</summary>
public interface IQuestOutboundSink
{
    /// <summary>Tells a player their own place in the quest chain (ADR-107).</summary>
    void SendQuestChangedEvent(ulong connectionId, CharacterQuest quest);
}
