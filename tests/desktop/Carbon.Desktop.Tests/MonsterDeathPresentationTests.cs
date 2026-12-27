// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class MonsterDeathPresentationTests
{
    [Fact]
    public void MonsterSpawnPose_After250ms_IsFullyVisible()
    {
        (float opacity, float scale) = MonsterSpawnPose.Sample(0.25f);

        opacity.Should().Be(1f);
        scale.Should().Be(1f);
    }

    [Fact]
    public async Task EntityLeftViewEvent_KilledMonster_EntersDyingBuffer()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent alive = MonsterSpawn(id: 900, health: 40f, maxHealth: 40f);
        using EntityEnteredViewEvent killed = MonsterSpawn(id: 901, health: 0f, maxHealth: 40f);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(alive);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(killed);
        using EntityLeftViewEvent despawn = new() { NetworkId = 901 };

        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(1);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task EntityLeftViewEvent_HealthyMonster_DoesNotEnterDyingBuffer()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent healthy = MonsterSpawn(id: 910, health: 40f, maxHealth: 40f);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(healthy);
        using EntityLeftViewEvent despawn = new() { NetworkId = 910 };

        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task DyingBuffer_AfterTheDeathAndTheLongestWait_IsEmpty()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent killed = MonsterSpawn(id: 920, health: 0f, maxHealth: 40f);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(killed);
        using EntityLeftViewEvent despawn = new() { NetworkId = 920 };
        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);

        session.Feature<RemoteFrameSession>().Advance(1.06f);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public void RigTilt_PositiveTilt_MovesTopOfRigTowardPositiveX()
    {
        Vector2 top = RigTilt.Rotate(new Vector2(0f, -10f), 25f * MathF.PI / 180f);

        top.X.Should().BeGreaterThan(0f);
        top.Y.Should().BeLessThan(-9f);
    }

    [Fact]
    public void RigTilt_ZeroTilt_LeavesOffsetUnchanged() =>
        RigTilt.Rotate(new Vector2(3f, -7f), 0f).Should().Be(new Vector2(3f, -7f));

    [Fact]
    public void DyingMonsterPresenter_DeathTilt_FollowsTheBlow()
    {
        float magnitude = MonsterDeathPose.ToppleRadians;

        DyingMonsterPresenter.SignedDeathTilt(new Vector2(1f, 0f), magnitude).Should().Be(magnitude);
        DyingMonsterPresenter.SignedDeathTilt(new Vector2(-1f, 0f), magnitude).Should().Be(-magnitude);
    }

    [Fact]
    public async Task OneShotMovingMonster_DespawnBeforeCombatHit_StillPlaysDeathAndUsesMonsterPosition()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent mob = MonsterSpawn(id: 930, health: 40f, maxHealth: 40f);
        mob.PositionX = 240f;
        mob.PositionY = 180f;
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(mob);

        // Race 1: TCP EntityLeftViewEvent arrives before UDP CombatHit(isKilled: true) while client sees full health.
        using EntityLeftViewEvent despawn = new() { NetworkId = 930 };
        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);
        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0, "healthy-looking despawn waits briefly before deciding");

        using CombatHitEvent killHit = new()
        {
            AttackerNetworkId = 1UL,
            DefenderNetworkId = 930UL,
            Damage = 60f,
            RemainingHealth = 0f,
            IsCritical = false,
            IsKilled = true,
        };
        session.Feature<CombatHitSession>().OnCombatHitEvent(killHit);

        DyingMonsterView[] dying = new DyingMonsterView[32];
        session.CopyDyingMonstersTo(dying).Should().Be(1, "the delayed killing hit recovers the stashed monster for its death collapse");
        dying[0].Entity.NetworkId.Should().Be(930UL);
        dying[0].Entity.Position.Should().Be(new Vector2(240f, 180f));

        System.Collections.Generic.List<Carbon.Desktop.Abstractions.Events.CombatFeedbackEvent> events = [];
        session.Events.DrainCombatEvents(events);
        events.Should().ContainSingle().Which.WorldPosition.Should().Be(new Vector2(240f, 180f));

        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task OneShotMovingMonster_StaleDeltaAfterKillHit_StillPlaysDeathOnceWithoutResurrecting()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent mob = MonsterSpawn(id: 940, health: 40f, maxHealth: 40f);
        mob.PositionX = 320f;
        mob.PositionY = 120f;
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(mob);

        // Moving monster hit kills it immediately; CombatHit arrives before stale delta & TCP despawn.
        using CombatHitEvent killHit = new()
        {
            AttackerNetworkId = 1UL,
            DefenderNetworkId = 940UL,
            Damage = 45f,
            RemainingHealth = 0f,
            IsCritical = true,
            IsKilled = true,
        };
        session.Feature<CombatHitSession>().OnCombatHitEvent(killHit);

        using EntityLeftViewEvent despawn = new() { NetworkId = 940UL };
        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);

        DyingMonsterView[] dying = new DyingMonsterView[32];
        session.CopyDyingMonstersTo(dying).Should().Be(1, "monster dies immediately on CombatHit and is not duplicated on Despawn");
        dying[0].Entity.NetworkId.Should().Be(940UL);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task HealthyMonsterAoiExit_ExpiresSilentlyWithoutDyingAnimation()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent healthy = MonsterSpawn(id: 950, health: 40f, maxHealth: 40f);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(healthy);
        using EntityLeftViewEvent despawn = new() { NetworkId = 950UL };
        session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(despawn);

        session.Feature<RemoteFrameSession>().Advance(2.0f);

        session.CopyDyingMonstersTo(new DyingMonsterView[32]).Should().Be(0);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    private static EntityEnteredViewEvent MonsterSpawn(ulong id, float health, float maxHealth) => new()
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
