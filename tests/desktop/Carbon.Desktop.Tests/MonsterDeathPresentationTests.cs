// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using System.Numerics;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class MonsterDeathPresentationTests
{
    [Fact]
    public void MonsterDeathPose_AtZero_IsFullFlashFullOpacity()
    {
        (float hitFlash, float scaleY, float tilt, float opacity) = MonsterDeathPose.Sample(0f);

        hitFlash.Should().Be(1f);
        scaleY.Should().Be(1f);
        tilt.Should().Be(0f);
        opacity.Should().Be(1f);
    }

    [Fact]
    public void MonsterDeathPose_AtEnd_IsInvisibleAndSquashed()
    {
        (float hitFlash, float scaleY, float tilt, float opacity) = MonsterDeathPose.Sample(0.55f);

        opacity.Should().Be(0f);
        scaleY.Should().BeApproximately(0.15f, 0.01f);
        tilt.Should().BeApproximately(25f * MathF.PI / 180f, 0.001f);
        hitFlash.Should().Be(0f);
    }

    [Fact]
    public void MonsterSpawnPose_After250ms_IsFullyVisible()
    {
        (float opacity, float scale) = MonsterSpawnPose.Sample(0.25f);

        opacity.Should().Be(1f);
        scale.Should().Be(1f);
    }

    [Fact]
    public async Task EntityDespawn_KilledMonster_EntersDyingBuffer()
    {
        MultiplayerSession session = new(new DesktopOptions());
        using EntitySpawn alive = MonsterSpawn(id: 900, health: 40f, maxHealth: 40f);
        using EntitySpawn killed = MonsterSpawn(id: 901, health: 0f, maxHealth: 40f);
        session.OnEntitySpawn(alive);
        session.OnEntitySpawn(killed);
        using EntityDespawn despawn = new() { NetworkId = 901 };

        session.OnEntityDespawn(despawn);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(1);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task EntityDespawn_HealthyMonster_DoesNotEnterDyingBuffer()
    {
        MultiplayerSession session = new(new DesktopOptions());
        using EntitySpawn healthy = MonsterSpawn(id: 910, health: 40f, maxHealth: 40f);
        session.OnEntitySpawn(healthy);
        using EntityDespawn despawn = new() { NetworkId = 910 };

        session.OnEntityDespawn(despawn);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task DyingBuffer_After600ms_IsEmpty()
    {
        MultiplayerSession session = new(new DesktopOptions());
        using EntitySpawn killed = MonsterSpawn(id: 920, health: 0f, maxHealth: 40f);
        session.OnEntitySpawn(killed);
        using EntityDespawn despawn = new() { NetworkId = 920 };
        session.OnEntityDespawn(despawn);

        session.AdvanceRemoteEntityPresentation(0.6f);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public void RigTiltScope_PositiveTilt_MovesTopOfRigTowardPositiveX()
    {
        float previous = RigTiltScope.Enter(25f * MathF.PI / 180f);
        try
        {
            Vector2 top = RigTiltScope.Rotate(new Vector2(0f, -10f));

            top.X.Should().BeGreaterThan(0f);
            top.Y.Should().BeLessThan(-9f);
        }
        finally
        {
            RigTiltScope.Exit(previous);
        }
    }

    [Fact]
    public void RigTiltScope_ZeroTilt_LeavesOffsetUnchanged()
    {
        float previous = RigTiltScope.Enter(0f);
        try
        {
            RigTiltScope.Rotate(new Vector2(3f, -7f)).Should().Be(new Vector2(3f, -7f));
        }
        finally
        {
            RigTiltScope.Exit(previous);
        }
    }

    [Fact]
    public void RigTiltScope_Exit_RestoresPreviousTilt()
    {
        float previous = RigTiltScope.Enter(0.4f);
        RigTiltScope.Exit(previous);

        RigTiltScope.Rotate(new Vector2(0f, -10f)).Should().Be(new Vector2(0f, -10f));
    }

    [Fact]
    public void DyingMonsterPresenter_DeathTilt_FollowsFacingSign()
    {
        float magnitude = MonsterDeathPose.EndTiltRadians;

        DyingMonsterPresenter.SignedDeathTilt(new Vector2(1f, 0f), magnitude).Should().Be(magnitude);
        DyingMonsterPresenter.SignedDeathTilt(new Vector2(-1f, 0f), magnitude).Should().Be(-magnitude);
    }

    private static EntitySpawn MonsterSpawn(ulong id, float health, float maxHealth) => new()
    {
        NetworkId = id,
        Kind = EntityKind.Monster,
        ArchetypeId = 1,
        Name = "Slime",
        PositionX = 100f,
        PositionY = 100f,
        Radius = 8f,
        CurrentHealth = health,
        MaxHealth = maxHealth,
    };
}
