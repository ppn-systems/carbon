// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Survival.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-029 server rules: procs on the secret roll, heavy hits, the poison fold, derived effects and persistence.</summary>
public sealed class StatusEffectServiceTests
{
    private const ushort WildSlimeArchetype = 101;
    private const ushort NoProcArchetype = 9999;
    private const ushort Slowed = 2;
    private const ushort Stunned = 4;

    [Fact]
    public void GiveBack_EffectsThatChangeTheLook_MarksTheBody()
    {
        StatusRig rig = new(entropyLabel: 1UL);
        _ = rig.Service.Apply(rig.Player, "burning", StatusSource.None);
        ActiveStatusEffect[] held = rig.Buffer.ActiveEffects.ToArray();
        rig.Service.Clear(rig.Player);
        rig.Simulation.ClearAllDirtyFlags();

        rig.Service.GiveBack(rig.Player, held);

        rig.Simulation.GetDirtyFlags(rig.Player).HasFlag(EntityDirtyMask.Custom).Should().BeTrue();
        rig.Buffer.ActiveEffects.ToArray().Should().Equal(held);
    }

    [Fact]
    public void Apply_ToAnEntityNoLongerAlive_IsRefused()
    {
        StatusRig rig = new(entropyLabel: 1UL);
        Entity gone = rig.Simulation.SpawnEntity(System.Numerics.Vector2.Zero, radius: 4f);
        rig.Simulation.DespawnEntity(gone);

        rig.Service.Apply(gone, "burning", StatusSource.None).Should().BeFalse();

        rig.Service.TryGetBuffer(gone, out _).Should().BeFalse();
    }

    [Fact]
    public void OnMonsterHit_FixedEntropy_SlimeProcsSlowOnThePinnedTicks()
    {
        List<ulong> procTicks = ProcTicks(entropyLabel: 7UL);

        procTicks.Should().Equal(
            [1UL, 3UL, 5UL, 9UL, 11UL, 12UL, 14UL, 17UL, 18UL, 21UL, 22UL, 28UL, 33UL],
            "a fixed secret replays the same 35 % slime slows");
        ProcTicks(entropyLabel: 8UL).Should().NotEqual(procTicks, "the roll follows the secret");
    }

    [Fact]
    public void OnMonsterHit_HeavyHit_StunsAtAQuarterOfMaxHealthOnly()
    {
        StatusRig h = new(entropyLabel: 1UL);

        h.Hits.OnMonsterHit(h.Player, 10UL, Entity.Null, 20UL, NoProcArchetype, dealt: 24.9f, victimMaxHealth: 100f, tick: 1UL).Should().BeFalse();
        h.Buffer.TryGet(Stunned, out _).Should().BeFalse();

        h.Hits.OnMonsterHit(h.Player, 10UL, Entity.Null, 20UL, NoProcArchetype, dealt: 25f, victimMaxHealth: 100f, tick: 2UL).Should().BeTrue();
        h.Buffer.TryGet(Stunned, out ActiveStatusEffect stun).Should().BeTrue();
        stun.Time.RemainingTicks.Should().Be(15U);
        stun.Origin.Source.Should().Be(StatusSource.HeavyHit);
        h.Buffer.IsStunned.Should().BeTrue();
        h.Buffer.MoveSpeedScale.Should().Be(0f);
    }

    [Fact]
    public void MirrorPoisonIntoNeeds_FoodPoisoning_DrivesTheNeedsPoisonUntilTheEffectEnds()
    {
        StatusRig h = new(entropyLabel: 1UL);
        h.Service.Apply(h.Player, "poisoned", StatusSource.Food, durationSeconds: 120f).Should().BeTrue();

        h.Service.MirrorPoisonIntoNeeds(h.Player);
        h.Simulation.Entities.GetComponent<NeedsComponent>(h.Player).PoisonRemainingSeconds.Should().Be(120f);

        h.Service.Clear(h.Player);
        h.Service.MirrorPoisonIntoNeeds(h.Player);
        h.Simulation.Entities.GetComponent<NeedsComponent>(h.Player).IsPoisoned.Should().BeFalse("the effect is the only source of poison");
    }

    [Fact]
    public void CollectEntries_HungryExhaustedAndWellFed_AreDerivedFromNeeds()
    {
        StatusRig h = new(entropyLabel: 1UL);
        ref NeedsComponent needs = ref h.Simulation.Entities.GetComponent<NeedsComponent>(h.Player);
        needs.Hunger = HungerState.UrgentlyHungry;
        needs.Fatigue = RestState.Exhausted;
        List<StatusEffectEntry> entries = [];

        h.OwnerList.Collect(h.Player, h.Needs, entries);

        entries.Should().Equal(
            new StatusEffectEntry(5, 2, 0U, 0U, 0.8f, (byte)StatusSource.Needs, 0),
            new StatusEffectEntry(7, 3, 0U, 0U, 0.85f, (byte)StatusSource.Needs, 0));

        needs.Hunger = HungerState.Fed;
        needs.Fatigue = RestState.Rested;
        entries.Clear();
        h.OwnerList.Collect(h.Player, h.Needs, entries);
        entries.Should().Equal(new StatusEffectEntry(8, 1, 0U, 0U, 1.5f, (byte)StatusSource.Needs, 0));
        (h.Buffer.HealthRegenMultiplier * h.FromNeeds.HealthRegenMultiplier(h.Player, h.Needs)).Should().Be(1.5f);
    }

    [Fact]
    public void TryGrantRested_WakingAtNinetyFivePercentRest_GrantsTheStaminaBuffOnlyThen()
    {
        StatusRig h = new(entropyLabel: 1UL);
        ref NeedsComponent needs = ref h.Simulation.Entities.GetComponent<NeedsComponent>(h.Player);
        needs.Rest = 94f;
        h.Service.TryGrantRested(h.Player).Should().BeFalse();

        needs.Rest = 95f;
        h.Service.TryGrantRested(h.Player).Should().BeTrue();
        h.Buffer.StaminaRegenMultiplier.Should().Be(1.25f);
        h.Buffer.TryGet(9, out ActiveStatusEffect rested).Should().BeTrue();
        rested.Time.RemainingTicks.Should().Be(18_000U);
    }

    [Fact]
    public void Serialize_SavesOnlyPersistedEffects()
    {
        StatusRig h = new(entropyLabel: 1UL);
        _ = h.Service.Apply(h.Player, "poisoned", StatusSource.Monster);
        _ = h.Service.Apply(h.Player, "poisoned", StatusSource.Monster);
        _ = h.Service.Apply(h.Player, "slowed", StatusSource.Monster);

        h.SavedText().Should().Be("v1;poisoned:10000:2:1", "a 3 s slow is not worth a relog");
    }

    [Fact]
    public void SerializeThenRestore_LevelledEffects_RoundTripTheLevel()
    {
        StatusRig saved = new(entropyLabel: 1UL);
        _ = saved.Service.Apply(saved.Player, "poisoned", StatusSource.Monster, level: 3);
        _ = saved.Service.Apply(saved.Player, "bleeding", StatusSource.Monster, level: 2);
        string persisted = saved.SavedText();
        persisted.Should().Be("v1;poisoned:10000:1:3;bleeding:6000:1:2");

        StatusRig loaded = new(entropyLabel: 1UL, spawnBuffer: false);
        loaded.Service.Restore(loaded.Player, persisted, loaded.Needs);

        loaded.Buffer.TryGet(1, out ActiveStatusEffect poison).Should().BeTrue();
        poison.Values.Level.Should().Be(3, "poison III restores with its level-3 damage");
        poison.Values.Pulse.MagnitudePerStack.Should().BeApproximately(0.04f, 1e-6f);
        loaded.Buffer.TryGet(3, out ActiveStatusEffect bleed).Should().BeTrue();
        bleed.Values.Level.Should().Be(2);
        bleed.Values.Pulse.MagnitudePerStack.Should().BeApproximately(0.015f, 1e-6f);
    }

    [Fact]
    public void Restore_PreReleaseRowsAreIgnoredWhenPersistedOnly_AndBadLevelsAreSkippedOrClamped()
    {
        StatusRig legacy = new(entropyLabel: 1UL, spawnBuffer: false);
        legacy.Service.Restore(legacy.Player, "poisoned:4000:2", legacy.Needs);
        legacy.Service.Restore(legacy.Player, "v2;poisoned:4000:2:1", legacy.Needs);
        legacy.Buffer.Count.Should().Be(0, "persisted character rows require the v1 prefix (ADR-073)");

        StatusRig v1 = new(entropyLabel: 1UL, spawnBuffer: false);
        v1.Service.Restore(v1.Player, "v1;poisoned:4000:1:0;bleeding:4000:1:200;rested:1000:1", v1.Needs);
        v1.Buffer.TryGet(1, out _).Should().BeFalse("level 0 is not a level");
        v1.Buffer.TryGet(3, out ActiveStatusEffect bleed).Should().BeTrue();
        bleed.Values.Level.Should().Be(5, "a level above maxLevel clamps to it");
        v1.Buffer.TryGet(9, out _).Should().BeFalse("a v1 row needs four fields per entry");
    }

    [Fact]
    public void Restore_SkipsUnknownAndMalformedEntriesAndClampsDurations()
    {
        StatusRig h = new(entropyLabel: 1UL, spawnBuffer: false);

        h.Service.Restore(h.Player, "v1;poisoned:4000:2:1;bogus:1000:1:1;bleeding:x:1:1;slowed:2000:1:1;rested:999999999:1:1;bleeding:1000:1", h.Needs);

        h.Buffer.TryGet(1, out ActiveStatusEffect poison).Should().BeTrue();
        (poison.Time.RemainingTicks, poison.Stacks).Should().Be((120U, 2));
        h.Buffer.TryGet(9, out ActiveStatusEffect rested).Should().BeTrue();
        rested.Time.RemainingTicks.Should().Be(18_000U, "rested is clamped to its 600 s duration");
        h.Buffer.Count.Should().Be(2, "unknown, malformed, never-saved and three-field entries are skipped");
    }

    [Fact]
    public void OnMonsterHit_RareProcSlimed_AppliesRootWithoutChangingSlowProcs()
    {
        ProcTicks(entropyLabel: 7UL).Should().Equal(
            [1UL, 3UL, 5UL, 9UL, 11UL, 12UL, 14UL, 17UL, 18UL, 21UL, 22UL, 28UL, 33UL],
            "adding rareProc channel -2 preserves the existing slow roll sequence");

        StatusRig h = new(entropyLabel: 7UL);
        int rootedCount = 0;
        for (ulong tick = 1UL; tick <= 40UL; tick++)
        {
            h.Service.Clear(h.Player);
            _ = h.Hits.OnMonsterHit(
                h.Player,
                10UL,
                Entity.Null,
                20UL,
                WildSlimeArchetype,
                dealt: 5f,
                victimMaxHealth: 100f,
                tick,
                rareProcEffectKey: "slimed",
                rareProcChance: 0.45f,
                rareProcLevel: 1);
            if (h.Buffer.MoveSpeedScale <= 0f)
            {
                rootedCount++;
            }
        }

        rootedCount.Should().BeGreaterThan(0).And.BeLessThan(40, "rare slime root procs randomly per hit");
    }

    [Fact]
    public void StatusMutations_WhenVisualMaskChanges_MarkEntityCustomDirty()
    {
        StatusRig h = new(entropyLabel: 11UL);
        h.Simulation.ClearAllDirtyFlags();

        h.Service.Apply(h.Player, "burning", StatusSource.Monster, 101).Should().BeTrue();
        h.Buffer.ActiveVisualMask.Should().HaveFlag(ActorVisualEffectMask.Burning);
        h.Simulation.GetDirtyFlags(h.Player).Should().HaveFlag(EntityDirtyMask.Custom);

        h.Simulation.ClearAllDirtyFlags();
        h.Service.ExtinguishInWater(h.Player, WaterDepthTier.Shallow).Should().BeTrue();
        h.Buffer.ActiveVisualMask.Should().NotHaveFlag(ActorVisualEffectMask.Burning);
        h.Simulation.GetDirtyFlags(h.Player).Should().HaveFlag(EntityDirtyMask.Custom);

        h.Service.Apply(h.Player, "slimed", StatusSource.Monster, 101).Should().BeTrue();
        h.Simulation.ClearAllDirtyFlags();
        h.Service.Clear(h.Player);
        h.Buffer.ActiveVisualMask.Should().Be(ActorVisualEffectMask.None);
        h.Simulation.GetDirtyFlags(h.Player).Should().HaveFlag(EntityDirtyMask.Custom);
    }

    private static List<ulong> ProcTicks(ulong entropyLabel)
    {
        StatusRig h = new(entropyLabel);
        List<ulong> ticks = [];
        for (ulong tick = 1UL; tick <= 40UL; tick++)
        {
            h.Service.Clear(h.Player);
            if (h.Hits.OnMonsterHit(h.Player, 10UL, Entity.Null, 20UL, WildSlimeArchetype, dealt: 5f, victimMaxHealth: 100f, tick))
            {
                h.Buffer.TryGet(Slowed, out ActiveStatusEffect slow).Should().BeTrue();
                slow.Origin.SourceId.Should().Be(WildSlimeArchetype);
                ticks.Add(tick);
            }
        }

        return ticks;
    }
}
