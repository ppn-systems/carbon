// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Core.Entities;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Behaviour tests for the replication rules that moved from <c>MultiplayerSession</c>'s packet handlers onto
/// <see cref="RemoteEntityState"/> (audit round 2, SRP-1 / OOP): equipment, attack phases and delta-batch rows, including
/// the sanitising of non-finite or out-of-range server input.
/// </summary>
public sealed class RemoteEntityStateTests
{
    private const float Precision = 1e-5f;

    [Fact]
    public void FromSpawn_CopiesTheSpawnAndAppliesItsDefaults()
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 42,
            Kind = EntityKind.Monster,
            ArchetypeId = 7,
            Name = "Wolf",
            PositionX = 10f,
            PositionY = -4f,
            VelocityX = 1f,
            VelocityY = 2f,
            Radius = 0f,
            CurrentHealth = 30f,
            MaxHealth = 40f,
            Level = 0,
            LootProtectionMs = 2500,
        };

        RemoteEntityState state = RemoteEntityState.FromSpawn(spawn, "entity.wolf");

        state.NetworkId.Should().Be(42UL);
        state.NameKey.Should().Be("entity.wolf");
        state.Motion.Position.Should().Be(new Vector2(10f, -4f));
        state.Motion.Velocity.Should().Be(new Vector2(1f, 2f));
        state.Radius.Should().Be(7f, "a missing radius falls back to the default body size");
        state.Level.Should().Be(1, "level 0 is shown as 1");
        state.LootProtectionRemaining.Should().BeApproximately(2.5f, Precision);
        state.Motion.FacingDir.Should().Be(new Vector2(0f, 1f));
    }

    [Fact]
    public void ArmorFx_IsCopiedFromSpawnAndReplacedByEquipmentBroadcast()
    {
        using EntityEnteredViewEvent spawn = new() { NetworkId = 3, Kind = EntityKind.Player, ChestUpgradeLevel = 5, ChestEnchantGlow = 0x23 };
        RemoteEntityState state = RemoteEntityState.FromSpawn(spawn, null);
        state.Outfit.Armor.ChestLevel.Should().Be(5);
        state.Outfit.Armor.ChestGlow.Should().Be(0x23);

        using EntityEquipmentChangedEvent pkt = new() { NetworkId = 3, FeetUpgradeLevel = 9, FeetEnchantGlow = 0x14 };
        state.ApplyEquipment(pkt);
        state.Outfit.Armor.Should().Be(new Carbon.Desktop.Abstractions.World.ArmorVfx(FeetLevel: 9, FeetGlow: 0x14));
    }

    [Fact]
    public void ApplyEquipment_CopiesGearAndClampsLevelAndMaxHealth()
    {
        RemoteEntityState state = Spawned(maxHealth: 50f);
        using EntityEquipmentChangedEvent pkt = new()
        {
            EquippedHeadId = 1,
            EquippedChestId = 2,
            EquippedLegsId = 3,
            EquippedFeetId = 4,
            EquippedWeaponId = 5,
            WeaponUpgradeLevel = 6,
            Power = 0UL,
            MaxHealth = 0.25f,
        };

        state.ApplyEquipment(pkt);

        (state.Outfit.HeadId, state.Outfit.ChestId, state.Outfit.LegsId, state.Outfit.FeetId, state.Outfit.WeaponId)
            .Should().Be((1, 2, 3, 4, 5));
        state.Outfit.WeaponUpgradeLevel.Should().Be(6);
        state.Power.Should().Be(100UL);
        state.MaxHealth.Should().Be(1f, "a positive max health is floored at 1");
    }

    [Fact]
    public void ApplyEquipment_ZeroMaxHealth_KeepsTheKnownMaxHealth()
    {
        RemoteEntityState state = Spawned(maxHealth: 50f);
        using EntityEquipmentChangedEvent pkt = new() { Power = 9_000UL, MaxHealth = 0f };

        state.ApplyEquipment(pkt);

        state.MaxHealth.Should().Be(50f);
        state.Power.Should().Be(9_000UL);
    }

    [Fact]
    public void ApplyAttackPhase_FiniteDirection_FacesItAndTimesThePhaseInServerTicks()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent earlier = Phase(AttackPhase.Windup, directionX: 1f, directionY: 0f);
        earlier.PhaseDurationTicks = 30;
        state.ApplyAttackPhase(earlier, tickRate: 30);
        state.Advance(0.7f);
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Windup, directionX: 3f, directionY: 4f);
        pkt.PhaseDurationTicks = 15;
        pkt.AttackKind = AttackKind.Spell;
        pkt.Shape = (AttackAreaShape)2;

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Motion.FacingDir.Should().Be(new Vector2(0.6f, 0.8f));
        state.Attack.Direction.Should().Be(new Vector2(0.6f, 0.8f));
        state.Attack.Phase.Should().Be(AttackPhase.Windup);
        state.Attack.Kind.Should().Be(AttackKind.Spell);
        state.Attack.View().Shape.Should().Be((AttackAreaShape)2);
        state.Attack.View().PhaseProgress.Should().Be(0f, "every phase restarts the local clock");
        state.Attack.PhaseSeconds.Should().BeApproximately(0.5f, Precision);
        state.Attack.Target.Should().Be(new Vector2(100f, 200f));
    }

    [Theory]
    [InlineData(0.25f, 0.125f)]
    [InlineData(1.5f, 0.5f)]
    [InlineData(float.NaN, 0f)]
    [InlineData(-1f, 0f)]
    public void ApplyAttackPhase_PhaseAlreadyUnderWay_StartsTheTelegraphAtItsProgress(float progress, float expectedElapsed)
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Windup, directionX: 1f, directionY: 0f);
        pkt.PhaseDurationTicks = 15;
        pkt.Progress = progress;

        state.ApplyAttackPhase(pkt, tickRate: 30);

        (state.Attack.View().PhaseProgress * state.Attack.PhaseSeconds).Should().BeApproximately(expectedElapsed, Precision, "Progress is the fraction of the 0.5 s phase already done");
    }

    [Fact]
    public void ApplyAttackPhase_PhaseNone_KeepsFacingButStillRecordsTheDirection()
    {
        RemoteEntityState state = Spawned();
        Vector2 facing = state.Motion.FacingDir;
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.None, directionX: 1f, directionY: 0f);

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Motion.FacingDir.Should().Be(facing);
        state.Attack.Direction.Should().Be(Vector2.UnitX);
    }

    [Theory]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.PositiveInfinity, 0f)]
    [InlineData(0.001f, 0.001f)]
    public void ApplyAttackPhase_NonFiniteOrTinyDirection_FallsBackToTheCurrentFacing(float x, float y)
    {
        RemoteEntityState state = Spawned();
        Vector2 facing = state.Motion.FacingDir;
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, x, y);

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Motion.FacingDir.Should().Be(facing);
        state.Attack.Direction.Should().Be(facing);
    }

    [Fact]
    public void ApplyAttackPhase_UnknownPhase_IsTreatedAsNoAttack()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Recovery + 1, 1f, 0f);

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Attack.Phase.Should().Be(AttackPhase.None);
    }

    [Fact]
    public void ApplyAttackPhase_RecoveryPhase_IsKept()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Recovery, 1f, 0f);

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Attack.Phase.Should().Be(AttackPhase.Recovery);
    }

    [Theory]
    [InlineData(1000f, 512f)]
    [InlineData(-5f, 0f)]
    [InlineData(float.NaN, 0f)]
    [InlineData(64f, 64f)]
    public void ApplyAttackPhase_AreaRadius_IsClampedToTheRenderableRange(float sent, float expected)
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, 1f, 0f);
        pkt.AreaRadius = sent;

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Attack.View().AreaRadius.Should().Be(expected);
    }

    [Theory]
    [InlineData(10f, MathF.PI)]
    [InlineData(-1f, 0f)]
    [InlineData(float.PositiveInfinity, 0f)]
    [InlineData(0.5f, 0.5f)]
    public void ApplyAttackPhase_HalfAngle_IsClampedToHalfACircle(float sent, float expected)
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, 1f, 0f);
        pkt.HalfAngleRadians = sent;

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Attack.View().HalfAngleRadians.Should().Be(expected);
    }

    [Fact]
    public void ApplyAttackPhase_NonFiniteTarget_AimsAtTheAttackerItself()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, 1f, 0f);
        pkt.TargetY = float.NaN;

        state.ApplyAttackPhase(pkt, tickRate: 30);

        state.Attack.Target.Should().Be(state.Motion.Position);
    }

    [Fact]
    public void ApplyAttackPhase_ZeroTickRate_TreatsTheDurationAsOneTickPerSecond()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, 1f, 0f);
        pkt.PhaseDurationTicks = 3;

        state.ApplyAttackPhase(pkt, tickRate: 0);

        state.Attack.PhaseSeconds.Should().Be(3f);
    }

    [Fact]
    public void ApplyDelta_FullRow_UpdatesTransformHealthFacingAndRecordsASnapshot()
    {
        RemoteEntityState state = Spawned();
        int before = state.Motion.PathPoints;
        using EntityDeltaBatchEvent batch = Batch(rows: 2);

        state.ApplyDelta(batch, index: 1, snapshotTime: 12.5);

        state.Motion.Position.Should().Be(new Vector2(11f, 21f));
        state.Motion.Velocity.Should().Be(new Vector2(0f, -3f));
        state.Motion.FacingDir.Should().Be(new Vector2(0f, -1f), "a velocity faster than 2 units/s turns the entity");
        state.CurrentHealth.Should().Be(81f);
        state.Motion.PathPoints.Should().Be(before + 1);
        state.Motion.Sample(12.5).Position.Should().Be(new Vector2(11f, 21f));
    }

    [Fact]
    public void ApplyDelta_TwoBatches_InterpolateBetweenTheirServerTimes()
    {
        RemoteEntityState state = Spawned();
        using EntityDeltaBatchEvent first = Batch(rows: 1);
        first.PositionsX = new float[] { 0f };
        first.PositionsY = new float[] { 0f };
        using EntityDeltaBatchEvent second = Batch(rows: 1);
        second.PositionsX = new float[] { 10f };
        second.PositionsY = new float[] { 20f };

        state.ApplyDelta(first, index: 0, snapshotTime: 1.0);
        state.ApplyDelta(second, index: 0, snapshotTime: 2.0);

        Vector2 midway = state.Motion.Sample(1.5).Position;
        midway.X.Should().BeApproximately(5f, 1e-3f);
        midway.Y.Should().BeApproximately(10f, 1e-3f);
    }

    [Fact]
    public void ApplyDelta_SlowVelocity_KeepsTheCurrentFacing()
    {
        RemoteEntityState state = Spawned();
        Vector2 facing = state.Motion.FacingDir;
        using EntityDeltaBatchEvent batch = Batch(rows: 1);
        batch.VelocitiesX = new float[] { 1.5f };
        batch.VelocitiesY = new float[] { 1.3f };

        state.ApplyDelta(batch, index: 0, snapshotTime: 1.0);

        state.Motion.Velocity.Should().Be(new Vector2(1.5f, 1.3f));
        state.Motion.FacingDir.Should().Be(facing, "|v|^2 = 3.94 is under the 4 threshold");
    }

    [Fact]
    public void ApplyDelta_ShortColumns_LeaveThoseFieldsAloneButStillRecordASnapshot()
    {
        RemoteEntityState state = Spawned(health: 33f);
        Vector2 position = state.Motion.Position;
        Vector2 velocity = state.Motion.Velocity;
        int before = state.Motion.PathPoints;
        using EntityDeltaBatchEvent batch = Batch(rows: 2);
        batch.PositionsY = new float[] { 1f };
        batch.VelocitiesX = new float[] { 1f };
        batch.CurrentHealths = ReadOnlyMemory<float>.Empty;

        state.ApplyDelta(batch, index: 1, snapshotTime: 3.0);

        state.Motion.Position.Should().Be(position);
        state.Motion.Velocity.Should().Be(velocity);
        state.CurrentHealth.Should().Be(33f);
        state.Motion.PathPoints.Should().Be(before + 1);
    }

    [Fact]
    public void BuildAttackView_ReportsClampedProgressThroughThePhase()
    {
        RemoteEntityState state = Spawned();
        using EntityAttackPhaseEvent pkt = Phase(AttackPhase.Active, 1f, 0f);
        pkt.PhaseDurationTicks = 10;
        state.ApplyAttackPhase(pkt, tickRate: 10);

        state.Advance(0.25f);
        AttackPhaseView quarter = state.Attack.View();
        state.Advance(5f);
        AttackPhaseView done = state.Attack.View();
        pkt.PhaseDurationTicks = 0;
        state.ApplyAttackPhase(pkt, tickRate: 10);
        AttackPhaseView instant = state.Attack.View();

        quarter.PhaseProgress.Should().BeApproximately(0.25f, Precision);
        done.PhaseProgress.Should().Be(1f);
        instant.PhaseProgress.Should().Be(1f);
    }

    private static RemoteEntityState Spawned(float maxHealth = 100f, float health = 100f)
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 7,
            Kind = EntityKind.Player,
            PositionX = 5f,
            PositionY = 6f,
            Radius = 8f,
            CurrentHealth = health,
            MaxHealth = maxHealth,
        };
        return RemoteEntityState.FromSpawn(spawn, nameKey: null);
    }

    private static EntityAttackPhaseEvent Phase(AttackPhase phase, float directionX, float directionY) => new()
    {
        Phase = phase,
        DirectionX = directionX,
        DirectionY = directionY,
        TargetX = 100f,
        TargetY = 200f,
        PhaseDurationTicks = 6,
    };

    private static EntityDeltaBatchEvent Batch(int rows)
    {
        ulong[] networkIds = new ulong[rows];
        float[] positionsX = new float[rows];
        float[] positionsY = new float[rows];
        float[] velocitiesX = new float[rows];
        float[] velocitiesY = new float[rows];
        float[] currentHealths = new float[rows];
        for (int i = 0; i < rows; i++)
        {
            networkIds[i] = 100UL + (ulong)i;
            positionsX[i] = 10f + i;
            positionsY[i] = 20f + i;
            velocitiesX[i] = 0f;
            velocitiesY[i] = -3f;
            currentHealths[i] = 80f + i;
        }

        return new EntityDeltaBatchEvent
        {
            NetworkIds = networkIds,
            PositionsX = positionsX,
            PositionsY = positionsY,
            VelocitiesX = velocitiesX,
            VelocitiesY = velocitiesY,
            CurrentHealths = currentHealths,
        };
    }
}
