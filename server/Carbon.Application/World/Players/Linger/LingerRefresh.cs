// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players.Gear;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Players.Steps;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Application.World.Players.Linger;

/// <summary>Everything the new client of a resumed player has not heard is sent again. Under the world lock.</summary>
internal sealed class LingerRefresh(
    PlayerExploration exploration,
    IBagUpdates replicator,
    IQuestArrival quests,
    IShrineSnapshots shrines,
    LookChange looks)
{
    /// <summary>Restates the player, with the look asked for now.</summary>
    public void RefreshLocked(PlayerState state, Vector2 position, CharacterLook? look)
    {
        state.ForgetSent();
        exploration.MarkStreamedLocked(state, position);
        state.IsStatsDirty = true;
        state.Companion.News.Restate(!state.Pets.IsEmpty);
        replicator.StageWallet(state);
        quests.EnterLocked(state);
        shrines.SendSnapshotLocked(state);
        looks.ApplyLocked(state, look);
    }
}
