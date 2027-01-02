// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Stamina;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

// A real world, its player stood on open ground, served through the step that swings every pending attack.
internal sealed class ActionHarness
{
    private const ulong Connection = 9UL;

    private readonly AuthoritativeWorld _world;
    private readonly NetworkIds _ids = new(900_000UL);

    public ActionHarness(
        DefinitionRegistry<ushort, SkillDefinition>? skills = null,
        Dictionary<string, float>? itemSwingCosts = null,
        Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? world = null)
    {
        _world = TestWorld.Create(this.Sinks, d =>
        {
            AuthoritativeWorldDependencies ready = d with
            {
                Entropy = TestGameplayEntropy.Create(1UL),
                Skills = skills ?? d.Skills,
                Stamina = StaminaTestConfig.Create(itemSwingCosts),
            };
            return world is null ? ready : world(ready);
        });
        for (int y = -10; y <= 10; y++)
        {
            for (int x = -10; x <= 10; x++)
            {
                _world.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        this.Player = this.Enter(Connection, "Tester");
        this.Simulation.Entities.SetTransform(this.Player.Entity, new Transform2D(Vector2.Zero));
        this.Simulation.Entities.SetHealth(this.Player.Entity, new HealthComponent(100f, 100f));
        this.Player.Stats = new DerivedCharacterStats(100f, 80f, 100f, 2f, 1f, 1f);
        this.Player.RefillVitals();
        this.Player.PendingAttackAbility = 0;
        this.Clock.WindTo(1000UL);
        this.Outbound.Pending.Clear();
        this.Player.ProtectedUntilTick = ulong.MaxValue;
        this.Wear = new EquipmentWearService(_world.Features.Tables, this.Outbound, new BagReplicator(this.Outbound), this.Host, this.Host);
    }

    internal RecordingSink Sinks { get; } = new();

    public AuthoritativeWorld World => _world;

    public ItemRules Rules => _world.Features.Tables.ItemRules;

    public WorldTickClock Clock => _world.Features.Clock;

    public ulong Tick
    {
        get => this.Clock.CurrentTick;
        set => this.Clock.WindTo(value);
    }

    public WorldSimulation Simulation => _world.Simulation;

    public OutboundTickBuffer Outbound => _world.Features.Outbound;

    public ProjectileService Projectiles => _world.Projectiles;

    public RecordingWornGear Host { get; } = new();

    public EquipmentWearService Wear { get; }

    public StaminaService Stamina => _world.Features.Stamina;

    public PlayerState Player { get; }

    public bool IsProtected => this.Player.ProtectedUntilTick != 0UL;

    public bool IsResting => this.Player.RestMode != RestMode.None;

    /// <summary>Sits the player down, so a test sees whether an act stands them up.</summary>
    public void Sit() => this.Player.RestMode = RestMode.Sitting;

    /// <summary>Serves the pending attack as the tick does; returns whether it stays pending.</summary>
    public bool Attack()
    {
        this.Player.HasPendingAttack = true;
        _world.Features.PlayerAttacks.StepLocked();
        return this.Player.HasPendingAttack;
    }

    /// <summary>Takes a second character into the world and stands them at <paramref name="at"/>.</summary>
    public PlayerState Join(Vector2 at)
    {
        PlayerState joined = this.Enter(Connection + 1UL, "Other");
        this.Simulation.Entities.SetTransform(joined.Entity, new Transform2D(at));
        return joined;
    }

    /// <summary>Runs ticks of the world, shots included.</summary>
    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            _world.StepFixedTick();
        }
    }

    /// <summary>Stuns the player.</summary>
    public void Stun() => _world.StatusRules.Apply(this.Player.Entity, "stunned", StatusSource.Monster).Should().BeTrue();

    private PlayerState Enter(ulong connection, string name)
    {
        CharacterRecord character = new(
            Guid.NewGuid(), Guid.NewGuid(), name, 1, default, 0f, 0f, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
        _world.TryEnterWorld(connection, character).Status.Should().Be(OpStatus.Ok);
        _world.Players.TryGetByConnection(connection, out PlayerState? player).Should().BeTrue();
        return player!;
    }

    /// <summary>Learns and equips <paramref name="skillId"/> with full pools.</summary>
    public void Ready(ushort skillId)
    {
        this.Player.Progression.SetSkillRank(skillId, 1);
        _ = this.Player.Progression.TryAutoAssignSkill(skillId);
        this.Host.RecomputeStats(this.Player);
        this.Player.RestoreMana(999f);
        this.Player.RestoreStamina(999f);
        this.Player.PendingAttackAim = new Vector2(100f, 0f);
    }

    /// <summary>Roots the player as the slime does.</summary>
    public void Root() => _world.StatusRules.Apply(this.Player.Entity, "slimed", StatusSource.Monster).Should().BeTrue();

    public Entity SpawnMonster(float health)
    {
        Entity mob = this.Simulation.SpawnNetworkEntity(_ids.Next(), new Vector2(5f, 0f), 8f);
        this.Simulation.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, 8f, false, WorldLayers.Monster, 0U));
        this.Simulation.Entities.SetHealth(mob, new HealthComponent(health, health));
        this.Player.PendingAttackAim = new Vector2(50f, 0f);
        return mob;
    }

    public ItemArchetype Find(Func<ItemArchetype, bool> predicate)
    {
        foreach (ItemArchetype item in this.Rules.Items.All)
        {
            if (predicate(item))
            {
                return item;
            }
        }

        throw new InvalidOperationException("No shipped item matches.");
    }

    public void Hold(ItemSlot slot) => this.Player.Inventory.SetSlot(0, in slot);

    public bool IsCooldownReady(uint abilityId) =>
        !this.Simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(this.Player.Entity, out CooldownTracker? tracker) ||
        tracker.IsReady(abilityId, this.Tick);

    public uint RemainingTicks(uint abilityId) =>
        this.Simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(this.Player.Entity, out CooldownTracker? tracker)
            ? tracker.GetRemainingTicks(abilityId, this.Tick)
            : 0U;

    public void StartCooldown(uint abilityId, uint durationTicks) =>
        this.Simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(this.Player.Entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, this.Tick, durationTicks);
}
