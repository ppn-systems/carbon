// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Shrines;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Players;

/// <summary>What the features of a world say to a player who has just been listed. Under the world lock.</summary>
internal sealed class PlayerGreeting(
    WorldBountyCoordinator bounties,
    CodexSaver codexSaver,
    CodexDiscoveries codex,
    QuestService quests,
    ShrineService shrines)
{
    /// <summary>Greets one player who stands on <paramref name="biome"/>.</summary>
    public void GreetLocked(PlayerState state, BiomeKind biome)
    {
        bounties.OnPlayerEntered(state.SourceCharacter.Id);
        codexSaver.OnPlayerEnteredLocked(state.SourceCharacter.Id);
        codex.SeedEntryStateLocked(state, biome);
        quests.EnterQuestLocked(state);
        shrines.SendSnapshotLocked(state);
    }
}
