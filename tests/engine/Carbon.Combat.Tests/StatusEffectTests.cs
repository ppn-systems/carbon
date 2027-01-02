// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Combat.Components;
using Carbon.Combat.Events;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>ADR-029: stacking rules, damage pulses on exact ticks, speed and expiry, and the shipped definitions.</summary>
public sealed class StatusEffectTests
{
    private const ushort TickRate = 30;
    private static readonly StatusEffectCatalog s_shipped = StatusEffectLoader.ShippedDefaults();

    [Fact]
    public void ApplyOrRefresh_RefreshRule_ResetsTheDurationAndKeepsOneStack()
    {
        StatusEffectBuffer buffer = new();
        ActiveStatusEffect stun = Create("stunned");
        buffer.ApplyOrRefresh(in stun).Should().BeTrue();
        Advance(buffer, 10);
        buffer.TryGet(stun.EffectId, out ActiveStatusEffect running).Should().BeTrue();
        running.Time.RemainingTicks.Should().Be(5U, "0.5 s at 30 Hz is 15 ticks, 10 have run");

        buffer.ApplyOrRefresh(in stun).Should().BeTrue();

        buffer.TryGet(stun.EffectId, out ActiveStatusEffect refreshed).Should().BeTrue();
        refreshed.Time.RemainingTicks.Should().Be(15U, "a refresh restarts the full duration");
        refreshed.Stacks.Should().Be(1);
    }

    [Fact]
    public void ApplyOrRefresh_StackRule_AddsStacksUpToTheCap()
    {
        StatusEffectBuffer buffer = new();
        ActiveStatusEffect poison = Create("poisoned");

        for (int i = 0; i < 4; i++)
        {
            _ = buffer.ApplyOrRefresh(in poison);
        }

        buffer.Count.Should().Be(1);
        buffer.TryGet(poison.EffectId, out ActiveStatusEffect stacked).Should().BeTrue();
        stacked.Stacks.Should().Be(3, "poisoned stacks up to 3");
        stacked.Time.RemainingTicks.Should().Be(300U);
    }

    [Fact]
    public void ApplyOrRefresh_StrongestRule_IgnoresWeakerReplacesStrongerAndExtendsEqual()
    {
        StatusEffectBuffer buffer = new();
        ActiveStatusEffect slow = Create("slowed");
        _ = buffer.ApplyOrRefresh(in slow);
        Advance(buffer, 30);

        buffer.ApplyOrRefresh(Slowing(slow, 0.8f)).Should().BeFalse("a weaker slow is ignored");
        buffer.MoveSpeedScale.Should().BeApproximately(0.6f, 1e-6f);
        buffer.TryGet(slow.EffectId, out ActiveStatusEffect afterWeak).Should().BeTrue();
        afterWeak.Time.RemainingTicks.Should().Be(60U);

        buffer.ApplyOrRefresh(in slow).Should().BeTrue("an equal slow extends the duration");
        buffer.TryGet(slow.EffectId, out ActiveStatusEffect afterEqual).Should().BeTrue();
        afterEqual.Time.RemainingTicks.Should().Be(90U);

        buffer.ApplyOrRefresh(Slowing(slow, 0.4f) with { Time = slow.Time with { RemainingTicks = 30U, DurationTicks = 30U } }).Should().BeTrue();
        buffer.MoveSpeedScale.Should().BeApproximately(0.4f, 1e-6f, "a stronger slow replaces the active one");
        buffer.TryGet(slow.EffectId, out ActiveStatusEffect afterStrong).Should().BeTrue();
        afterStrong.Time.RemainingTicks.Should().Be(30U);
    }

    [Fact]
    public void Version_ChangesOnApplyAndExpiry_ButNotOnPulsesOrCountdown()
    {
        StatusEffectBuffer buffer = new();
        uint start = buffer.Version;
        _ = buffer.ApplyOrRefresh(Create("poisoned"));
        uint applied = buffer.Version;
        applied.Should().NotBe(start);

        Advance(buffer, 299);
        buffer.Version.Should().Be(applied, "four pulses and the countdown are not news to the client");

        Advance(buffer, 1);
        buffer.Count.Should().Be(0);
        buffer.Version.Should().NotBe(applied, "the expiry must be sent");
    }

    [Fact]
    public void StatusEffectSystem_Poisoned_DealsOnePerStackEveryTwoSecondsOnExactTicksThenExpires()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 100f);
        _ = buffer.ApplyOrRefresh(Create("poisoned"));
        _ = buffer.ApplyOrRefresh(Create("poisoned"));

        Step(world, 59);
        world.Entities.GetHealth(target).Current.Should().Be(100f, "the first pulse is due 2 s (60 ticks) after the apply");

        Step(world, 1);
        world.Entities.GetHealth(target).Current.Should().BeApproximately(95f, 1e-4f, "two stacks deal 5% (5 HP) per pulse");

        Step(world, 240);
        world.Entities.GetHealth(target).Current.Should().BeApproximately(75f, 1e-4f, "pulses land on ticks 60, 120, 180, 240 and 300");
        buffer.Count.Should().Be(0, "10 s have elapsed");

        Step(world, 60);
        world.Entities.GetHealth(target).Current.Should().BeApproximately(75f, 1e-4f, "an expired effect deals nothing");
    }

    [Fact]
    public void StatusEffectSystem_NonLethalPoison_StopsAtOneHitPoint()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 1.5f);
        _ = buffer.ApplyOrRefresh(Create("poisoned"));

        Step(world, 60);
        world.Entities.GetHealth(target).Current.Should().Be(1f);

        Step(world, 60);
        world.Entities.GetHealth(target).Current.Should().Be(1f, "poison never takes the last hit point");
    }

    [Fact]
    public void StatusEffectSystem_LethalBleeding_KillsAndPublishesTheKill()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 0.5f);
        _ = buffer.ApplyOrRefresh(Create("bleeding"));

        Step(world, 30);

        world.Entities.GetHealth(target).Current.Should().Be(0f);
        world.Events.Read<EntityKilledEvent>().Length.Should().Be(1);
        world.Events.Read<StatusPulseEvent>()[0].Applied.Should().Be(0.5f, "the pulse reports what it actually removed");
    }

    [Fact]
    public void StatusEffectSystem_SlowAndStun_SetTheMoveScaleAndExpiryRestoresIt()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 100f);
        _ = buffer.ApplyOrRefresh(Create("slowed"));

        Step(world, 1);
        world.Entities.GetComponent<CombatStateComponent>(target).MoveSpeedScale.Should().BeApproximately(0.6f, 1e-6f);

        _ = buffer.ApplyOrRefresh(Create("stunned"));
        Step(world, 1);
        world.Entities.GetComponent<CombatStateComponent>(target).MoveSpeedScale.Should().Be(0f);
        world.Entities.GetComponent<CombatStateComponent>(target).CanAct.Should().BeFalse();

        Step(world, 88);
        buffer.Count.Should().Be(0, "the 3 s slow ends on tick 90");
        world.Entities.GetComponent<CombatStateComponent>(target).MoveSpeedScale.Should().Be(1f);
    }

    [Fact]
    public void StatusEffectSystem_PoisonLevelTwo_DealsTheConfiguredLevelTwoDamagePerPulse()
    {
        (WorldSimulation levelOneWorld, Entity levelOneTarget, StatusEffectBuffer levelOne) = CreateWorld(health: 100f);
        (WorldSimulation levelTwoWorld, Entity levelTwoTarget, StatusEffectBuffer levelTwo) = CreateWorld(health: 100f);
        _ = levelOne.ApplyOrRefresh(Create("poisoned", level: 1));
        _ = levelTwo.ApplyOrRefresh(Create("poisoned", level: 2));

        Step(levelOneWorld, 60);
        Step(levelTwoWorld, 60);

        levelOneWorld.Entities.GetHealth(levelOneTarget).Current.Should().BeApproximately(97.5f, 1e-4f, "poison I deals 2.5% max HP per pulse");
        levelTwoWorld.Entities.GetHealth(levelTwoTarget).Current.Should().BeApproximately(96.75f, 1e-4f, "poison II deals 3.25% max HP per pulse");
        levelTwoWorld.Events.Read<StatusPulseEvent>()[0].Level.Should().Be(2, "the pulse carries the level to the tinted combat hit");
    }

    [Fact]
    public void StatusEffectSystem_PercentMaxHealthEffects_ScaleWithTargetMaxHealth()
    {
        (WorldSimulation lowWorld, Entity lowTarget, StatusEffectBuffer lowBuffer) = CreateWorld(health: 100f, maxHealth: 100f);
        (WorldSimulation highWorld, Entity highTarget, StatusEffectBuffer highBuffer) = CreateWorld(health: 1000f, maxHealth: 1000f);
        _ = lowBuffer.ApplyOrRefresh(Create("burning"));
        _ = highBuffer.ApplyOrRefresh(Create("burning"));

        Step(lowWorld, 30);
        Step(highWorld, 30);

        lowWorld.Entities.GetHealth(lowTarget).Current.Should().BeApproximately(98f, 1e-3f, "2% of 100 max HP = 2 damage");
        highWorld.Entities.GetHealth(highTarget).Current.Should().BeApproximately(980f, 1e-2f, "2% of 1000 max HP = 20 damage");

        Action invalidPercent = () => StatusEffectLoader.FromJson(
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "bad", "icon": "i", "durationSeconds": 5, "tickIntervalSeconds": 1, "isPercentMaxHealth": true, "magnitude": 1.5 } ] }""");
        invalidPercent.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ApplyOrRefresh_StrongestRule_LevelThreeThenLevelOne_KeepsLevelThreeAndItsDuration()
    {
        StatusEffectBuffer buffer = new();
        _ = buffer.ApplyOrRefresh(Create("slowed", level: 3));
        Advance(buffer, 60);

        buffer.ApplyOrRefresh(Create("slowed", level: 1)).Should().BeFalse("a lower level is ignored");

        buffer.TryGet(2, out ActiveStatusEffect slow).Should().BeTrue();
        slow.Values.Level.Should().Be(3);
        slow.Time.RemainingTicks.Should().Be(30U, "a lower level never shortens or refreshes a higher one");
        buffer.MoveSpeedScale.Should().BeApproximately(0.4f, 1e-6f, "slow III is 0.6 - 2 x 0.1");

        buffer.ApplyOrRefresh(Create("slowed", level: 4)).Should().BeTrue("a higher level replaces the active one");
        buffer.TryGet(2, out ActiveStatusEffect upgraded).Should().BeTrue();
        (upgraded.Values.Level, upgraded.Time.RemainingTicks).Should().Be((4, 90U));
        buffer.MoveSpeedScale.Should().BeApproximately(0.3f, 1e-6f);
    }

    [Fact]
    public void ApplyOrRefresh_RefreshRule_SameLevelRefreshesHigherUpgradesLowerIsIgnored()
    {
        StatusEffectBuffer buffer = new();
        ActiveStatusEffect stun = Create("stunned");
        _ = buffer.ApplyOrRefresh(AtLevel(stun, 2));
        Advance(buffer, 10);

        buffer.ApplyOrRefresh(AtLevel(stun, 2)).Should().BeTrue();
        buffer.TryGet(stun.EffectId, out ActiveStatusEffect refreshed).Should().BeTrue();
        (refreshed.Values.Level, refreshed.Time.RemainingTicks).Should().Be((2, 15U), "the same level restarts the full duration");

        Advance(buffer, 10);
        buffer.ApplyOrRefresh(AtLevel(stun, 1)).Should().BeFalse("a lower level cannot cut a higher one short");
        buffer.TryGet(stun.EffectId, out ActiveStatusEffect kept).Should().BeTrue();
        (kept.Values.Level, kept.Time.RemainingTicks).Should().Be((2, 5U));

        buffer.ApplyOrRefresh(AtLevel(stun, 3)).Should().BeTrue();
        buffer.TryGet(stun.EffectId, out ActiveStatusEffect upgraded).Should().BeTrue();
        (upgraded.Values.Level, upgraded.Time.RemainingTicks).Should().Be((3, 15U), "a higher level upgrades and refreshes");
    }

    [Fact]
    public void ApplyOrRefresh_StackRule_LowerLevelAddsAStackButKeepsTheHigherLevelAndItsDamage()
    {
        StatusEffectBuffer buffer = new();
        _ = buffer.ApplyOrRefresh(Create("poisoned", level: 3));
        _ = buffer.ApplyOrRefresh(Create("poisoned", level: 1));

        buffer.TryGet(1, out ActiveStatusEffect stacked).Should().BeTrue();
        (stacked.Stacks, stacked.Values.Level).Should().Be((2, 3), "the weaker source counts as a hit, not a downgrade");
        stacked.Values.Pulse.MagnitudePerStack.Should().BeApproximately(0.04f, 1e-6f);

        _ = buffer.ApplyOrRefresh(Create("poisoned", level: 4));
        buffer.TryGet(1, out ActiveStatusEffect upgraded).Should().BeTrue();
        (upgraded.Stacks, upgraded.Values.Level).Should().Be((3, 4), "an upgrade keeps the stacks");
        upgraded.Values.Pulse.MagnitudePerStack.Should().BeApproximately(0.0475f, 1e-6f);
    }

    [Fact]
    public void ToEffect_SlowAtMaxLevelAndBeyond_NeverStopsTheTarget()
    {
        s_shipped.TryGetByKey("slowed", out StatusEffectDefinition slowed).Should().BeTrue();
        ActiveStatusEffect shippedMax = Create("slowed", level: byte.MaxValue);
        shippedMax.Values.Level.Should().Be(slowed.MaxLevel, "levels clamp to maxLevel");
        shippedMax.Values.Modifiers.MoveSpeed.Should().BeApproximately(0.2f, 1e-6f, "slow V is 0.6 - 4 x 0.1");

        StatusEffectCatalog steep = StatusEffectLoader.FromJson(
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "slowed", "icon": "i", "durationSeconds": 3, "stacking": "Strongest", "moveSpeedMultiplier": 0.6, "maxLevel": 255, "moveSpeedMultiplierPerLevel": -0.3 } ] }""");
        steep.TryGet(1, out StatusEffectDefinition def).Should().BeTrue();
        StatusEffectBuffer buffer = new();
        _ = buffer.ApplyOrRefresh(new StatusApplication(def, Entity.Null, StatusSource.Monster, 101, Level: 255).ToEffect(TickRate, 0f));

        buffer.MoveSpeedScale.Should().Be(StatusEffectDefinition.MinMoveSpeedMultiplier, "speed is clamped above 0 at any level");
        def.MoveSpeedMultiplierAt(3).Should().Be(StatusEffectDefinition.MinMoveSpeedMultiplier, "0.6 - 2 x 0.3 would be 0");
    }

    [Fact]
    public void ToEffect_RegenBuffLevels_ScaleTheMultiplierAndLevelZeroIsLevelOne()
    {
        StatusEffectCatalog catalog = StatusEffectLoader.FromJson(
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "fed", "icon": "i", "durationSeconds": 60, "healthRegenMultiplier": 1.5, "staminaRegenMultiplier": 1.2, "maxLevel": 3, "healthRegenMultiplierPerLevel": 0.25, "staminaRegenMultiplierPerLevel": 0.1 } ] }""");
        catalog.TryGet(1, out StatusEffectDefinition def).Should().BeTrue();

        ActiveStatusEffect none = new StatusApplication(def, Entity.Null, StatusSource.None, 0, Level: 0).ToEffect(TickRate, 0f);
        ActiveStatusEffect third = new StatusApplication(def, Entity.Null, StatusSource.None, 0, Level: 3).ToEffect(TickRate, 0f);

        (none.Values.Level, none.Values.Modifiers.HealthRegen).Should().Be((1, 1.5f), "0 is not a level; it applies as I");
        third.Values.Modifiers.HealthRegen.Should().Be(2f);
        third.Values.Modifiers.StaminaRegen.Should().BeApproximately(1.4f, 1e-6f);
    }

    [Fact]
    public void LoadFromJson_InvalidDocuments_AreRejected()
    {
        const string Effect = """{ "id": 1, "key": "a", "icon": "i", "durationSeconds": 1 }""";
        string[] invalid =
        [
            $$"""{ "schemaVersion": 1, "effects": [ {{Effect}}, {{Effect.Replace("\"a\"", "\"b\"", StringComparison.Ordinal)}} ] }""",
            $$"""{ "schemaVersion": 1, "effects": [ {{Effect}} ], "monsterProcs": [ { "monster": "m", "effect": "missing", "chance": 0.5 } ] }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "a", "icon": "i", "derived": "Hungry", "durationSeconds": 5 } ] }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "a", "icon": "i", "durationSeconds": 1, "magnitude": 2 } ] }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "A b", "icon": "i", "durationSeconds": 1 } ] }""",
            """{ "schemaVersion": 1, "effects": [], "unknown": 1 }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "a", "icon": "i", "durationSeconds": 1, "maxLevel": 0 } ] }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "a", "icon": "i", "durationSeconds": 1, "tickIntervalSeconds": 1, "magnitude": 1, "magnitudePerLevel": 1 } ] }""",
            """{ "schemaVersion": 1, "effects": [ { "id": 1, "key": "a", "icon": "i", "durationSeconds": 1, "maxLevel": 3, "magnitudePerLevel": 1 } ] }""",
        ];

        foreach (string json in invalid)
        {
            Action load = () => StatusEffectLoader.FromJson(json);
            load.Should().Throw<InvalidDataException>(json);
        }
    }

    [Fact]
    public void LoadShippedDefaults_HasTheAdrEffectsAndRules()
    {
        s_shipped.Effects.Should().HaveCount(33, "ADR-029, drowning (ADR-032), the four ADR-036 effects, iron_aegis/war_haste (ADR-048), slimed, ADR-077 buffs, unsaddled (ADR-105), protected (ADR-124), the four food buffs (ADR-125) the four shrine blessings (ADR-126), travel_weary (ADR-187), thermal_ease (ADR-213) and sinking_light (ADR-231)");
        s_shipped.TryGetByKey("travel_weary", out StatusEffectDefinition weary).Should().BeTrue();
        weary.SurvivesDeath.Should().BeTrue("death does not end the wait");
        weary.Persist.Should().BeTrue();
        weary.DurationSeconds.Should().Be(180f);
        s_shipped.TryGetByKey("slimed", out StatusEffectDefinition slimed).Should().BeTrue();
        slimed.Root.Should().BeTrue();
        s_shipped.HeavyHitEffect!.Key.Should().Be("stunned");
        s_shipped.HeavyHitMinDamageFraction.Should().Be(0.25f);
        s_shipped.RestedEffect!.Key.Should().Be("rested");
        s_shipped.GetDerived(StatusDerivation.Tired)!.MaxStacks.Should().Be(3);
        s_shipped.TryGetByKey("well_fed", out StatusEffectDefinition wellFed).Should().BeTrue();
        wellFed.HealthRegenMultiplier.Should().Be(1.5f);

        // ADR-032: drowning kills, and nothing heals a player while it lasts.
        s_shipped.TryGetByKey("drowning", out StatusEffectDefinition drowning).Should().BeTrue();
        drowning.Lethal.Should().BeTrue();
        drowning.HealthRegenMultiplier.Should().Be(0f);
    }

    [Fact]
    public void ResetForReuse_ClearsEffectsAndResetsVersion_AndAttachmentStoreReusesInstance()
    {
        WorldSimulation world = new(tickRate: TickRate);
        EntityAttachmentStore<StatusEffectBuffer> store = world.Entities.GetAttachmentStore<StatusEffectBuffer>();

        Entity first = world.SpawnEntity(Vector2.Zero, radius: 4f);
        StatusEffectBuffer buffer = store.GetOrAdd(first, static () => new StatusEffectBuffer());
        buffer.ApplyOrRefresh(Create("poisoned")).Should().BeTrue();
        buffer.Count.Should().Be(1);
        buffer.Version.Should().Be(1u);

        world.DespawnEntity(first);

        buffer.Count.Should().Be(0);
        buffer.Version.Should().Be(0u);
        buffer.ActiveEffects.Length.Should().Be(0);

        Entity second = world.SpawnEntity(Vector2.Zero, radius: 4f);
        StatusEffectBuffer reused = store.GetOrAdd(second, static () => new StatusEffectBuffer());
        ReferenceEquals(buffer, reused).Should().BeTrue("despawning returns IReusableAttachment instances to the pool");
    }

    [Fact]
    public void Slimed_RootsTargetInPlaceWhileAllowingNonMovementActions()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 100f);
        world.Entities.SetVelocity(target, new Velocity2D(new Vector2(120f, 0f)));
        ActiveStatusEffect slimed = Create("slimed");
        buffer.ApplyOrRefresh(in slimed).Should().BeTrue();

        Step(world, 1);

        buffer.ActiveControlMask.Should().HaveFlag(CrowdControlMask.Rooted);
        buffer.MoveSpeedScale.Should().Be(0f);
        world.Entities.GetVelocity(target).Linear.Should().Be(Vector2.Zero);
        CombatStateComponent combat = world.Entities.GetComponent<CombatStateComponent>(target);
        combat.CanMove.Should().BeFalse();
        combat.CanAct.Should().BeTrue("root glues feet in place without stunning attacks");
    }

    [Fact]
    public void ActiveVisualMask_ReflectsEffects_AndExpiryMarksCustomDirty()
    {
        (WorldSimulation world, Entity target, StatusEffectBuffer buffer) = CreateWorld(health: 100f);
        ActiveStatusEffect slimed = Create("slimed");
        ActiveStatusEffect haste = Create("war_haste", level: 2);
        ActiveStatusEffect burning = Create("burning");
        buffer.ApplyOrRefresh(in slimed).Should().BeTrue();
        buffer.ApplyOrRefresh(in haste).Should().BeTrue();
        buffer.ApplyOrRefresh(in burning).Should().BeTrue();

        buffer.ActiveVisualMask.Should().Be(ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste | ActorVisualEffectMask.Burning);

        // Clear initial dirty flags, then step past slimed duration (2 s = 60 ticks at 30 Hz).
        world.ClearAllDirtyFlags();
        Step(world, 60);

        buffer.ActiveVisualMask.Should().NotHaveFlag(ActorVisualEffectMask.Slimed);
        world.GetDirtyFlags(target).Should().HaveFlag(EntityDirtyMask.Custom);
    }

    [Fact]
    public void Pass_RunsEveryEffectDownAtOnce_AndRemovesTheOnesThatRanOut()
    {
        StatusEffectBuffer buffer = new();
        ActiveStatusEffect poison = Create("poisoned");
        ActiveStatusEffect stun = Create("stunned");
        _ = buffer.ApplyOrRefresh(in poison);
        _ = buffer.ApplyOrRefresh(in stun);
        uint before = buffer.Version;

        buffer.Pass(poison.Time.RemainingTicks - 1).Should().BeTrue();

        buffer.Count.Should().Be(1);
        buffer.TryGet(poison.EffectId, out ActiveStatusEffect left).Should().BeTrue();
        left.Time.RemainingTicks.Should().Be(1U);
        buffer.Version.Should().NotBe(before, "who reads the buffer has to read it again");

        buffer.Pass(1).Should().BeTrue();
        buffer.Count.Should().Be(0);
        buffer.Pass(100).Should().BeFalse("there is nothing left to run down");
    }

    private static ActiveStatusEffect Create(string key, byte level = 1)
    {
        s_shipped.TryGetByKey(key, out StatusEffectDefinition def).Should().BeTrue();
        return new StatusApplication(def, Entity.Null, StatusSource.Monster, 101, Level: level).ToEffect(TickRate, 0f);
    }

    private static ActiveStatusEffect AtLevel(ActiveStatusEffect effect, byte level) =>
        effect with { Values = effect.Values with { Level = level } };

    private static ActiveStatusEffect Slowing(ActiveStatusEffect effect, float moveSpeed) =>
        effect with { Values = effect.Values with { Modifiers = effect.Values.Modifiers with { MoveSpeed = moveSpeed } } };

    private static void Advance(StatusEffectBuffer buffer, int ticks)
    {
        Span<StatusPulseEvent> pulses = stackalloc StatusPulseEvent[8];
        for (int i = 0; i < ticks; i++)
        {
            buffer.AdvanceTick(Entity.Null, pulses, out _);
        }
    }

    private static (WorldSimulation World, Entity Target, StatusEffectBuffer Buffer) CreateWorld(float health, float maxHealth = 100f)
    {
        WorldSimulation world = new(tickRate: TickRate);
        world.RegisterSystem(new StatusEffectSystem());
        Entity target = world.SpawnEntity(new Vector2(20f, 0f), radius: 4f);
        world.Entities.SetHealth(target, new HealthComponent(health, maxHealth));
        StatusEffectBuffer buffer = world.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(target, static () => new StatusEffectBuffer());
        return (world, target, buffer);
    }

    private static void Step(WorldSimulation world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            ulong tick = (ulong)i + 1UL; // StatusEffectSystem counts its own ticks; the index is informational.
            world.Events.Clear<StatusPulseEvent>();
            world.Events.Clear<EntityKilledEvent>();
            world.Events.Clear<DamageEvent>();
            world.Tick(new FixedTickArgs(tick, 1f / TickRate, tick / (double)TickRate));
        }
    }
}
