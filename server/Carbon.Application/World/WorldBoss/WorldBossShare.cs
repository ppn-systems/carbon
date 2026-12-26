// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.WorldBoss;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>Rolls and pays one share of a defeated boss. Call under the world lock.</summary>
internal sealed class WorldBossShare(
    GameplayEntropy entropy,
    IWorldClock clock,
    WorldSimulation simulation,
    WorldBossShareItems items,
    RewardDelivery delivery,
    WorldBossShareDeeds deeds,
    WorldBossFight fight)
{
    public void PayLocked(WorldBossTable table, GameEconomy economy, in WorldBossDue due)
    {
        PlayerState state = due.State;
        BossClaim claim = due.Claim;
        DeterministicRandom random = entropy.KeyAt(clock.CurrentTick)
            .CreateRandom(GameplayDomain.WorldBoss, clock.CurrentTick, state.Session.PlayerNetworkId);
        WorldBossReward reward = table.Roll(claim.Monster, due.Stage, due.Budget, economy.Prices, ref random);

        Vector2 feet = simulation.Entities.GetTransform(state.Entity).Position;
        int changedSlots = items.GiveLocked(economy, state, feet, claim.CharacterId, in reward);

        // The purse was asked for the most the roll can pay, so this pays.
        _ = delivery.TryPay(state, reward.Gold, 0L, CurrencyReason.WorldBoss);
        deeds.GrantLocked(state, in claim, due.Stage, changedSlots > 0);

        if (claim.Turn == fight.Turn)
        {
            ref BossContribution fighter = ref CollectionsMarshal.GetValueRefOrAddDefault(fight.Fighters, claim.CharacterId, out _);
            fighter.Gold = reward.Gold;
            fighter.Items = reward.MaterialCount + (reward.BossMaterialId == 0U ? 0 : 1) + (reward.SignatureId == 0U ? 0 : 1);
        }
    }
}
