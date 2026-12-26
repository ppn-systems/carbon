// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System.Numerics;
using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Economy.Death;
using Carbon.Economy.Loot;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// The world's economy (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): config-driven monster loot rolled
/// on kills (item stacks and gold/diamond piles dropped as ground loot reserved for the killer, ADR-019) and wallet sync messages. Deterministic per (gameplay secret, tick, victim), ADR-026.
/// Called only under the world lock.
/// </summary>
internal sealed class EconomyService
{
    /// <summary>Most item stacks one kill can drop.</summary>
    public const int MaxLootStacksPerKill = 16;

    /// <summary>Squared reach to a trader NPC for trading.</summary>
    public const float VendorRangeSq = 175f * 175f;

    // The fallen swam or walked: deep water is open to them, a cliff is not.
    private const uint SwimmerOnTheGround = uint.MaxValue & ~TerrainMask.DeepWater;

    private readonly IGameplayEntropy _entropy;
    private readonly ushort _tickRate;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly GroundLootService _groundLoot;
    private readonly OutboundTickBuffer _outbound;
    private readonly TileWalkabilityGrid _ground;

    /// <summary>Initializes a new instance of the <see cref="EconomyService"/> class.</summary>
    public EconomyService(
        IGameplayEntropy entropy,
        ushort tickRate,
        WorldTables tables,
        IWorldClock clock,
        GroundLootService groundLoot,
        OutboundTickBuffer outbound,
        TileWalkabilityGrid ground)
    {
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _ground = ground ?? throw new ArgumentNullException(nameof(ground));
    }

    /// <summary>Maps a <see cref="WorldActorCatalog"/> monster archetype to its <c>loot.json</c> table id.</summary>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <returns>The loot table id, or <see langword="null"/> for actors without one.</returns>
    public static string? ResolveLootTableId(ushort archetypeId) => archetypeId switch
    {
        WorldActorCatalog.WildSlime => "slime",
        WorldActorCatalog.SkeletonArcher => "skeleton",
        WorldActorCatalog.OrcShaman => "orc",
        WorldActorCatalog.CrimsonDemon => "demon",
        WorldActorCatalog.RockGolem => "golem",
        WorldActorCatalog.FrostWolf => "wolf",
        WorldActorCatalog.AshWraith => "wraith",
        WorldActorCatalog.DeathKnight => "death_knight",
        _ => null,
    };

    /// <summary>Loot table of a won base defence battle (server-only, <c>loot.json</c>).</summary>
    public const string DefenceRewardTableId = "defence_reward";

    /// <summary>
    /// Rolls the config loot table of a killed monster and drops everything near the corpse: the item stacks and one pile
    /// each of gold and diamonds. The drops are reserved for <paramref name="killer"/> for
    /// <c>economy.json → groundLoot.ownerProtectionSeconds</c> and despawn after <c>killLootLifetimeSeconds</c>; picking a
    /// pile up credits the wallet (<see cref="GroundLootPickupService.TryPickup"/>).
    /// </summary>
    /// <remarks><paramref name="tableId"/> is the monster definition's <c>lootTableId</c> (falls back to <see cref="ResolveLootTableId"/>).</remarks>
    /// <returns><see langword="false"/> when no economy or table applies.</returns>
    public bool TryRollLoot(PlayerState killer, string? tableId, ushort monsterLevel, ulong victimNetworkId, Vector2 position, int killerStage = 1, PartyShare? share = null, int bonusRoll = 0)
    {
        ArgumentNullException.ThrowIfNull(killer);
        GameEconomy? economy = _tables.Economy;
        if (economy is null
            || tableId is null
            || !economy.Loot.TryGet(tableId, out LootTable? table))
        {
            return false;
        }

        ulong tick = _clock.CurrentTick;
        LootContext context = new(monsterLevel, killerStage, IsElite: table.IsElite, IsBoss: table.IsBoss, IsBonusRoll: bonusRoll > 0);
        DeterministicRandom random = LootRoller.CreateRandom(_entropy.KeyAt(tick), tick, victimNetworkId, bonusRoll);
        LootPityState pity = killer.LootPity;
        Span<LootDrop> drops = stackalloc LootDrop[MaxLootStacksPerKill];
        LootRollOutcome result = LootRoller.Roll(table, context, ref random, ref pity, drops);
        killer.LootPity = pity;

        LootClaim claim = this.CreateKillClaim(economy.Config.GroundLoot, killer.Session, tick);
        for (int i = 0; i < result.ItemCount; i++)
        {
            LootDrop drop = drops[i];
            float durability = economy.Items.TryGet(drop.ItemId, out ItemCatalogEntry? item) ? item.MaxDurability : 0f;
            ItemSlot stack = new(drop.ItemId, drop.Quantity, Durability: durability);
            Vector2 offset = new(((i % 4) - 1.5f) * 10f, i / 4 * 8f);
            // ADR-101 D5: a party's item drops go to the members near the kill in turn; the piles stay the killer's.
            LootClaim owned = share is not null && share.IsShared(killer)
                ? this.CreateKillClaim(economy.Config.GroundLoot, share.NextLootOwner(killer).Session, tick)
                : claim;
            _groundLoot.SpawnClaimed(position + offset, in stack, in owned);
        }

        _groundLoot.SpawnCurrency(position + new Vector2(-6f, -10f), CurrencyKind.Gold, result.Gold, in claim);
        _groundLoot.SpawnCurrency(position + new Vector2(6f, -10f), CurrencyKind.Diamond, result.Diamonds, in claim);
        return true;
    }

    /// <summary>
    /// Bursts the reward of a won base defence battle out of the guard post (ADR-096 D6): the <c>defence_reward</c> table
    /// at the battle's level, claimed by <paramref name="claimant"/>, its gold booked as <see cref="CurrencyReason.Defence"/>.
    /// </summary>
    public void DropDefenceReward(PlayerState claimant, int level, ulong sourceId, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(claimant);
        GameEconomy? economy = _tables.Economy;
        if (economy is null || !economy.Loot.TryGet(DefenceRewardTableId, out LootTable? table))
        {
            return;
        }

        ulong tick = _clock.CurrentTick;
        ushort sourceLevel = (ushort)Math.Clamp(level, 1, ushort.MaxValue);
        LootContext context = new(sourceLevel, sourceLevel, IsElite: true); // Gold is certain, not a per-kill chance.
        DeterministicRandom random = LootRoller.CreateRandom(_entropy.KeyAt(tick), tick, sourceId);
        LootPityState pity = default;
        Span<LootDrop> drops = stackalloc LootDrop[MaxLootStacksPerKill];
        LootRollOutcome result = LootRoller.Roll(table, context, ref random, ref pity, drops);
        LootClaim claim = this.CreateKillClaim(economy.Config.GroundLoot, claimant.Session, tick);
        for (int i = 0; i < result.ItemCount; i++)
        {
            float durability = economy.Items.TryGet(drops[i].ItemId, out ItemCatalogEntry? item) ? item.MaxDurability : 0f;
            ItemSlot stack = new(drops[i].ItemId, drops[i].Quantity, Durability: durability);
            _groundLoot.SpawnClaimed(position + new Vector2(((i % 4) - 1.5f) * 14f, 14f + (i / 4 * 10f)), in stack, in claim);
        }

        _groundLoot.SpawnCurrency(position + new Vector2(0f, -14f), CurrencyKind.Gold, result.Gold, in claim, CurrencyReason.Defence);
    }

    /// <summary>Drops one item of a kill, reserved for <paramref name="owner"/>.</summary>
    public void SpawnKillDrop(PlayerState owner, Vector2 position, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(owner);
        LootClaim claim = this.CreateKillClaim(_tables.GroundLoot, owner.Session, _clock.CurrentTick);
        _groundLoot.SpawnClaimed(position, in item, in claim);
    }

    /// <summary>
    /// Evaluates whether a fallback monster catalog drop is kept after applying the configured over-level item penalty.
    /// </summary>
    public bool ShouldDropFallbackLoot(int playerLevel, int monsterLevel, bool isBoss, ref DeterministicRandom random)
    {
        GameEconomy? economy = _tables.Economy;
        if (economy is null)
        {
            return true;
        }

        int keepPercent = LootTable.ComputeItemDropKeepPercent(economy.Config.ItemDropLevelPenalty, monsterLevel, playerLevel, isBoss);
        return keepPercent >= 100 || (keepPercent > 0 && random.NextInt(0, 100) < keepPercent);
    }

    /// <summary>
    /// Takes the death penalty from a player who just died (ADR-031): debits <c>economy.json → deathPenalty</c>'s share of
    /// their carried gold and drops exactly that amount as one to <c>maxPiles</c> gold piles around <paramref name="position"/>; a pile
    /// thrown where the body could not have stepped lies at <paramref name="position"/> itself.
    /// The piles are reserved for the dead player for <c>ownerProtectionSeconds</c>, then anyone may take them. Sizes and
    /// scatter come from the secret gameplay entropy (ADR-026). Diamonds are never taken.
    /// </summary>
    /// <returns>The gold dropped (0 without an economy, below the minimum level, or with an empty purse).</returns>
    public long DropDeathGold(PlayerState victim, Vector2 position, int victimStage = 1)
    {
        ArgumentNullException.ThrowIfNull(victim);
        GameEconomy? economy = _tables.Economy;
        if (economy is null)
        {
            return 0L;
        }

        DeathPenaltyConfig rules = economy.Config.DeathPenalty;
        long loss = DeathGoldPenalty.ComputeLoss(rules, victim.Wallet.Gold, victimStage);
        if (loss <= 0L)
        {
            return 0L;
        }

        ulong tick = _clock.CurrentTick;
        if (!victim.Wallet.TrySpend(CurrencyKind.Gold, loss, CurrencyReason.DeathDrop, tick).IsOk)
        {
            return 0L;
        }

        DeterministicRandom random = _entropy.KeyAt(tick).CreateRandom(GameplayDomain.DeathDrop, tick, victim.Session.PlayerNetworkId);
        Span<long> piles = stackalloc long[DeathGoldPenalty.MaxPilesLimit];
        int count = DeathGoldPenalty.SplitIntoPiles(rules, loss, ref random, piles);
        LootClaim claim = LootClaim.Create(
            rules.OwnerProtectionSeconds,
            rules.LootLifetimeSeconds,
            victim.Session.CharacterId,
            victim.Session.PlayerNetworkId,
            tick,
            _tickRate);
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = random.NextUnitVector2() * random.NextFloat(10f, 30f);
            Vector2 thrown = position + offset;
            // Never where the fallen could not have stepped: in rock, behind a wall or a closed corner, below a cliff.
            Vector2 lies = _ground.CanStep(position, thrown, SwimmerOnTheGround) ? thrown : position;
            _groundLoot.SpawnCurrency(lies, CurrencyKind.Gold, piles[i], in claim, CurrencyReason.DeathDrop);
        }

        this.QueueWalletSync(victim);
        return loss;
    }

    /// <summary>Queues the player's wallet balances for its client.</summary>
    public void QueueWalletSync(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
    }

    /// <summary>Builds the claim of a kill at <paramref name="tick"/>: owner protection and ground lifetime from config.</summary>
    private LootClaim CreateKillClaim(GroundLootConfig rules, ConnectedPlayerSession killer, ulong tick) =>
        LootClaim.ForKill(rules, killer.CharacterId, killer.PlayerNetworkId, tick, _tickRate);
}
