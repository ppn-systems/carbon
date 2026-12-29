// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Economy.Death;
using Carbon.Economy.Loot;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Death;

/// <summary>The gold a death leaves on the ground (ADR-031). Call under the world lock.</summary>
internal sealed class DeathGold(
    CharacterSaveHolds holds,
    DerivedStats derived,
    IGameplayEntropy entropy,
    IWorldClock clock,
    WorldTables tables,
    ClaimedThrows throws,
    BagReplicator replicator)
{
    /// <returns>The gold dropped.</returns>
    public long DropLocked(PlayerState victim, Vector2 position) =>
        // Gold on the ground while the victim's record is held by a vault commit, or owed by another world, would exist twice.
        holds.IsHeldOrOwedElsewhere(victim.SourceCharacter.Id)
            ? 0L
            : this.TakeLocked(victim, position, derived.Config.StagePower.GetEquivalentStage(victim.Power));

    /// <summary>
    /// Debits <c>economy.json → deathPenalty</c>'s share of the carried gold and drops exactly that amount as one to
    /// <c>maxPiles</c> gold piles around <paramref name="position"/>; a pile thrown where the body could not have stepped
    /// lies at <paramref name="position"/> itself. Sizes and scatter come from the secret gameplay entropy (ADR-026).
    /// Diamonds are never taken.
    /// </summary>
    /// <returns>The gold dropped (0 without an economy, below the minimum level, or with an empty purse).</returns>
    public long TakeLocked(PlayerState victim, Vector2 position, int victimStage)
    {
        ArgumentNullException.ThrowIfNull(victim);
        if (tables.DeathPenalty is not { } rules)
        {
            return 0L;
        }

        long loss = DeathGoldPenalty.ComputeLoss(rules, victim.Wallet.Gold, victimStage);
        if (loss <= 0L)
        {
            return 0L;
        }

        ulong tick = clock.CurrentTick;
        if (!victim.Wallet.TrySpend(CurrencyKind.Gold, loss, CurrencyReason.DeathDrop, tick).IsOk)
        {
            return 0L;
        }

        DeterministicRandom random = entropy.KeyAt(tick).CreateRandom(GameplayDomain.DeathDrop, tick, victim.Session.PlayerNetworkId);
        Span<long> piles = stackalloc long[DeathGoldPenalty.MaxPilesLimit];
        int count = DeathGoldPenalty.SplitIntoPiles(rules, loss, ref random, piles);
        LootClaim claim = throws.ClaimOfDeath(rules, victim.Session);
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = random.NextUnitVector2() * random.NextFloat(10f, 30f);
            throws.Pile(position, offset, CurrencyKind.Gold, piles[i], in claim, CurrencyReason.DeathDrop);
        }

        replicator.StageWallet(victim);
        return loss;
    }
}
