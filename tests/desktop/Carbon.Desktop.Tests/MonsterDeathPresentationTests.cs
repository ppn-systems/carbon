// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.VectorArt.Animation;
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
