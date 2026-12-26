// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.WorldChat;
using Carbon.Economy;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// Whether a player can be paid a claim where they are, and with what budget. An arena or the war field pays nothing
/// (<paramref name="pays"/>): the claim waits until the player has left. Call under the world lock.
/// </summary>
internal sealed class WorldBossPayability(
    WorldSimulation simulation, BagLocks bags, CharacterProgressionService progression, WorldChatService chat, bool pays)
{
    /// <summary>
    /// Prices a claim. False when it has to wait; <paramref name="told"/> then says whether the player has heard that their
    /// wallet holds it back.
    /// </summary>
    public bool TryPriceLocked(
        WorldBossTable table, GameEconomy economy, PlayerState state, in BossClaim claim, out int stage, out double budget, out bool told)
    {
        stage = 0;
        budget = 0d;
        told = claim.Told;
        if (!pays || !simulation.Entities.HasTransform(state.Entity) || bags.IsBagLocked(state.Session.ConnectionId))
        {
            return false;
        }

        stage = progression.Config.StagePower.GetEquivalentStage(state.Power);
        budget = economy.EstimateBandKillGoldPerHour(stage, stage) * table.Settings.RewardHuntingHours;

        // The roll is made once, when it is paid, so the wallet is asked for the most it can pay: the budget.
        long most = WorldBossTable.MostGold(budget);
        if (WalletRoom.Fits(state, most, 0L))
        {
            return true;
        }

        if (!claim.Told)
        {
            WalletRoom.Tell(chat, state, most, 0L);
        }

        told = true;
        return false;
    }
}
