// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Creatures;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Host.Tests;

/// <summary>One player with the progression services of a world, outside a world.</summary>
internal sealed class ProgressionFixture
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();
    private static readonly CreatureContent s_creatures = CreatureContent.LoadDefault();
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    public ProgressionFixture(ulong power = 100UL, ulong potential = 0UL, long gold = 0)
    {
        ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
        CharacterRecord character = new(
            session.CharacterId, session.AccountId, "Tester", power, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch, Potential: potential);
        this.Player = new PlayerState(session, this.Simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity))
        {
            Power = power,
            Potential = potential,
            Wallet = new Wallet(900UL),
        };
        this.Player.Wallet.Restore(gold, 0L, 0UL);
        this.Simulation.Entities.SetHealth(this.Player.Entity, new HealthComponent(50f, 100f));
        WorldTables tables = TestTables.Of(s_rules);
        WorldTickClock clock = TestClock.At(7UL);
        this.Derived = new DerivedStats(this.Simulation, s_config, tables);
        this.Attributes = new AttributeAllocation(this.Simulation, this.Derived, this.Dirty.Add);
        this.Incoming = new IncomingDamage(this.Simulation, this.Derived, s_creatures.Catalog, clock, TestGameplayEntropy.Create(1UL));
        this.Training = new SkillTrainingService(this.Derived, tables, clock, this.Dirty.Add, this.WalletSyncs.Add, this.Attributes);
        this.Derived.Recompute(this.Player);
    }

    public WorldSimulation Simulation { get; } = new();

    public PlayerState Player { get; }

    public DerivedStats Derived { get; }

    public AttributeAllocation Attributes { get; }

    public IncomingDamage Incoming { get; }

    public SkillTrainingService Training { get; }

    public List<PlayerState> Dirty { get; } = [];

    public List<PlayerState> WalletSyncs { get; } = [];
}
