// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What clip, gear and looks each kind of remote body is drawn with, and that the figure drawn follows them.</summary>
public sealed class RemoteStanceTests
{
    private const ushort Wolf = 103;
    private const ushort MireMatriarch = 127;
    private const ushort Sword = 1;
    private const float Now = 2f;

    // Network id 1 breathes 0.13 s ahead of the clock.
    private const float IdleTime = Now + 0.13f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault()!;
    private static readonly StillWorld s_world = new();
    private static readonly Vector2 s_running = new(60f, 0f);

    [Fact]
    public void Player_StandsIdleOrWalks_WithItsWeaponInHand()
    {
        RemoteStance standing = OfPlayer(Player());
        RemoteStance walking = OfPlayer(Player() with { Velocity = s_running });

        (standing.Clip, standing.Time, standing.IsNormalized).Should().Be(("idle", IdleTime, false));
        walking.Clip.Should().Be("walk");
        standing.Loadout.WeaponId.Should().Be(Sword);
        standing.Loadout.ChestId.Should().Be(7);
        standing.Weapon.Should().NotBeNull();
        (standing.Overlays, standing.Tremble, standing.Action.IsActive).Should().Be((RigOverlay.None, 0f, false));
    }

    [Fact]
    public void Player_InTheAir_DoesNotWalk() =>
        OfPlayer(Player() with { Velocity = s_running, JumpHeight = 9f }).Clip.Should().Be("idle");

    [Fact]
    public void Player_WhoFell_LiesAtTheEndOfTheFall_WhateverItWasDoing()
    {
        RemoteStance stance = OfPlayer(Swinging() with { CurrentHealth = 0f });

        (stance.Clip, stance.Time, stance.IsNormalized).Should().Be(("downed", 1f, true));
        stance.Action.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Player_WhoSwings_IsAsFarIntoTheClipAsIntoTheSwing()
    {
        RemoteStance stance = OfPlayer(Swinging());

        stance.IsNormalized.Should().BeTrue();
        stance.Time.Should().BeApproximately(0.75f, 1e-4f);
        stance.Clip.Should().NotBe("idle").And.NotBe("walk");
        stance.Action.Kind.Should().Be(ActionAnimationKind.SwordSlash);
    }

    [Fact]
    public void Player_AboardABoat_HoldsNothing()
    {
        RemoteEntityView player = Player();
        ActorFooting aboard = ActorFooting.Remote(s_world, in player, s_art) with { Aboard = true };

        RemoteStance stance = OfPlayer(player, aboard);

        (stance.Weapon, stance.Loadout.WeaponId).Should().Be((null, 0));
    }

    [Fact]
    public void Player_WhoSits_HoldsNothing()
    {
        RemoteEntityView player = Player();
        ActorFooting sitting = ActorFooting.Remote(s_world, in player, s_art) with { Rest = RestMode.Sitting };

        RemoteStance stance = OfPlayer(player, sitting);

        stance.Clip.Should().Be("sit");
        (stance.Weapon, stance.Loadout.WeaponId).Should().Be((null, 0));
    }

    [Fact]
    public void Player_InWarHaste_BurnsAndStandsStillForWhoAsks()
    {
        RemoteEntityView hasty = Player() with { VisualEffects = ActorVisualEffectMask.WarHaste };

        OfPlayer(hasty).Overlays.Should().Be(RigOverlay.Rage);
        OfPlayer(hasty, feel: new ImpactFeelOptions(ReduceMotion: true)).Overlays.Should().Be(RigOverlay.Rage | RigOverlay.Still);
    }

    [Theory]
    [InlineData(false, 0f, "idle")]
    [InlineData(true, 0f, "walk")]
    [InlineData(true, 1.5f, "walk")]
    [InlineData(true, 1.6f, "idle")]
    [InlineData(true, float.NaN, "walk")]
    public void Villager_WalksOnlyOnTheGround(bool moving, float height, string clip)
    {
        RemoteEntityView villager = Body(EntityKind.Npc, 1);

        RemoteStance stance = RemoteStance.OfVillager(in villager, moving, height, isNight: false, Now);

        (stance.Clip, stance.Time, stance.IsNormalized, stance.Tremble).Should().Be((clip, IdleTime, false, 0f));
    }

    [Theory]
    [InlineData(false, RigOverlay.None)]
    [InlineData(true, RigOverlay.AfterDark)]
    public void Villager_DressesForTheNight(bool isNight, RigOverlay overlays)
    {
        RemoteEntityView villager = Body(EntityKind.Npc, 1);

        RemoteStance.OfVillager(in villager, moving: false, 0f, isNight, Now).Overlays.Should().Be(overlays);
    }

    [Fact]
    public void Monster_HasHostileEyes_AndAGlowAtNight()
    {
        RemoteEntityView wolf = Body(EntityKind.Monster, Wolf);

        OfBeast(wolf).Overlays.Should().Be(RigOverlay.HostileEyes);
        OfBeast(wolf, isNight: true).Overlays.Should().Be(RigOverlay.HostileEyes | RigOverlay.NightGlow);
        OfBeast(wolf with { VisualEffects = ActorVisualEffectMask.WarHaste }).Overlays.Should().Be(RigOverlay.HostileEyes | RigOverlay.Rage);
        OfBeast(wolf with { Rank = MonsterRank.Mythic }).Overlays.Should().HaveFlag(RigOverlay.Mythic);
    }

    [Fact]
    public void Monster_WindingUp_IsInItsAttackClipAndTrembles()
    {
        RemoteStance stance = OfBeast(WindingUp());

        stance.Clip.Should().StartWith("attack");
        stance.IsNormalized.Should().BeTrue();
        stance.Tremble.Should().BeApproximately(0.8f * 0.75f * MathF.Sin(Now * 70f), 1e-3f);
    }

    [Fact]
    public void Monster_WithArms_WearsAndHoldsThem()
    {
        RemoteStance bare = OfBeast(Body(EntityKind.Monster, Wolf));
        RemoteStance armed = OfBeast(Body(EntityKind.Monster, Wolf) with { EquippedWeaponId = Sword, EquippedChestId = 7 });

        (bare.Weapon, bare.Loadout).Should().Be((null, default));
        armed.Weapon.Should().NotBeNull();
        (armed.Loadout.WeaponId, armed.Loadout.ChestId).Should().Be((Sword, 7));
    }

    [Fact]
    public void Pet_Sits_AndIsNoEnemyAtNight()
    {
        RemoteEntityView pet = Body(EntityKind.Pet, Wolf) with { Posture = new PetPosture(PetAct.Sits, 1.25f) };

        RemoteStance stance = OfBeast(pet, isNight: true);

        stance.Clip.Should().StartWith("rest");
        (stance.Time, stance.IsNormalized, stance.Overlays).Should().Be((1.25f, false, RigOverlay.None));
    }

    [Fact]
    public void Drawn_MonsterWindingUp_IsShiftedByTheTremble()
    {
        RemoteEntityView boss = WindingUp();
        const float Later = Now + 0.02f;
        float shift = OfBeast(boss, now: Later).Tremble - OfBeast(boss, now: Now).Tremble;
        MathF.Abs(shift).Should().BeGreaterThan(0.1f);

        ShareMovedBy(Drawn(boss, Now), Drawn(boss, Later), shift).Should().BeGreaterThan(0.9f);
    }

    private static RemoteEntityView Body(EntityKind kind, ushort archetype) =>
        new(1UL, kind, "b", s_world.LocalPlayerInterpolatedPosition, Vector2.Zero, 8f, 100f, 100f, archetype, FacingDirection: Vector2.UnitX);

    private static RemoteEntityView Player() => Body(EntityKind.Player, 0) with { EquippedWeaponId = Sword, EquippedChestId = 7 };

    // Three quarters into a swing of 0.4 s.
    private static RemoteEntityView Swinging() =>
        Player() with { ActiveActionKind = ActionAnimationKind.SwordSlash, AttackAnimDuration = 0.4f, AttackAnimRemaining = 0.1f };

    // The tremble grows from 0.8 of the wind-up on: at 0.95 it is at three quarters.
    private static RemoteEntityView WindingUp() => Body(EntityKind.Monster, MireMatriarch) with
    {
        Attack = new AttackPhaseView(AttackKind.Melee, AttackPhase.Windup, 0.95f, Vector2.Zero, Vector2.UnitX, 40f, 0.5f, default),
    };

    private static RemoteStance OfPlayer(RemoteEntityView player, ActorFooting? stands = null, ImpactFeelOptions? feel = null)
    {
        ActorFooting.TryRig(s_world, in player, s_art, out CompiledVectorRig? rig, out _).Should().BeTrue();
        ActorFooting footing = stands ?? ActorFooting.Remote(s_world, in player, s_art);
        return RemoteStance.OfPlayer(
            s_art, rig!, in player, in footing, default, default, posedByCast: false, moving: player.Velocity != Vector2.Zero, feel ?? ImpactFeelOptions.Default, Now);
    }

    private static RemoteStance OfBeast(RemoteEntityView beast, bool isNight = false, float now = Now)
    {
        s_art.TryGetMonster(beast.ArchetypeId, out CompiledVectorRig? rig).Should().BeTrue();
        return RemoteStance.OfBeast(s_art, rig!, in beast, Direction8.East, 0f, isNight, ImpactFeelOptions.Default, now);
    }

    private static IReadOnlyList<VertexColor> Drawn(RemoteEntityView body, float now)
    {
        using GeometryCapture capture = new();
        WorldActorRenderer actors = new(s_art, new LootDropTracker());
        return capture.Draw(batch => actors.DrawRemoteEntity(
            batch, s_world, in body, new ImpactPresenter(), ImpactFeelOptions.Default, [], now, plain: false, isNight: false));
    }

    private static float ShareMovedBy(IReadOnlyList<VertexColor> before, IReadOnlyList<VertexColor> after, float shift)
    {
        before.Should().NotBeEmpty();
        after.Should().HaveSameCount(before);
        return before.Zip(after).Count(pair => Vector2.Distance(pair.First.Position + new Vector2(shift, 0f), pair.Second.Position) < 0.01f) / (float)before.Count;
    }
}
