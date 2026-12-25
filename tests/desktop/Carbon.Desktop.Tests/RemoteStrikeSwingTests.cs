// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Somebody else swings once for a strike: not for the pulses of a poison, and not again for a shot they were already seen to make.</summary>
public sealed class RemoteStrikeSwingTests
{
    private const ulong Attacker = 700UL;
    private const ulong Defender = 701UL;
    private const ushort BowItemId = 24;
    private const byte VenomVolleyId = 6; // "venom_volley" in skills.json

    [Fact]
    public async Task APoisonPulse_StartsNoSwingAndTurnsNobody()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, weapon: 0);
        Vector2 facing = View(session).FacingDirection;

        Hit(session, damage: 3f, statusEffectId: 2);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        View(session).FacingDirection.Should().Be(facing);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task TheNoticeOfADeath_StartsNoSwing()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, weapon: 0);

        Hit(session, damage: 0f, statusEffectId: 0, isKilled: true);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task APlainBlow_StartsASwing()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, weapon: 0);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().NotBe(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AMonsterWhosePhasesAreAnnounced_IsNotSwungAgainByItsHit()
    {
        MultiplayerSession session = Arrange(EntityKind.Monster, weapon: 0);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AnArrowThatLandsAfterTheBowWasDrawn_DrawsItOnlyOnce()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, BowItemId);
        Cast(session, AbilityInputEncoding.EncodePlayerProjectileCast(1));
        float drawn = View(session).AttackAnimDuration;
        session.AdvanceRemoteEntityPresentation(drawn + 0.05f);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task TheShotsOfASkill_StartNoSwingOfTheirOwn()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, weapon: 0);
        Cast(session, VenomVolleyId);
        session.AdvanceRemoteEntityPresentation(View(session).AttackAnimDuration + 0.05f);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlowAfterTheShotsHaveLanded_SwingsAgain()
    {
        MultiplayerSession session = Arrange(EntityKind.Player, weapon: 0);
        Cast(session, VenomVolleyId);
        session.AdvanceRemoteEntityPresentation(3f);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().NotBe(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public void EveryShippedShot_LandsWithinTheTimeItIsWaitedFor()
    {
        foreach (ItemArchetype item in ItemRules.LoadShippedDefaults().Items.All)
        {
            if (item.ProjectileSpeed > 0f)
            {
                (item.AttackRange / item.ProjectileSpeed).Should().BeLessThanOrEqualTo(SwingRules.ShotFlightSeconds, "item {0}", item.Id);
            }
        }

        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.EffectKind == SkillEffectKind.ProjectileVolley)
            {
                SkillSpec spec = skill.EvaluateRank(skill.MaxRank);
                float speed = skill.ProjectileSpeed > 0f ? skill.ProjectileSpeed : 390f;
                float range = spec.CastRange > 0f ? spec.CastRange : 240f;
                (range / speed).Should().BeLessThanOrEqualTo(SwingRules.ShotFlightSeconds, "skill {0}", skill.Id);
            }
        }
    }

    private static MultiplayerSession Arrange(EntityKind kind, ushort weapon)
    {
        MultiplayerSession session = new(new DesktopOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        Spawn(session, Attacker, kind, 100f, weapon);
        Spawn(session, Defender, EntityKind.Player, 140f, weapon: 0);
        return session;
    }

    private static void Spawn(MultiplayerSession session, ulong networkId, EntityKind kind, float x, ushort weapon)
    {
        using EntitySpawn spawn = new()
        {
            NetworkId = networkId,
            Kind = kind,
            Name = "other",
            PositionX = x,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
            EquippedWeaponId = weapon,
        };
        session.OnEntitySpawn(spawn);
    }

    private static void Cast(MultiplayerSession session, byte abilitySlot)
    {
        using SkillCastBroadcast cast = new() { CasterNetworkId = Attacker, AbilitySlot = abilitySlot, AimX = 190f, AimY = 100f };
        RemoteEntitySession remotes = (RemoteEntitySession)typeof(MultiplayerSession)
            .GetField("_remotes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
        remotes.OnSkillCastBroadcast(cast);
    }

    private static void Hit(MultiplayerSession session, float damage, ushort statusEffectId, bool isKilled = false)
    {
        using CombatHit hit = new()
        {
            AttackerNetworkId = Attacker,
            DefenderNetworkId = Defender,
            Damage = damage,
            RemainingHealth = isKilled ? 0f : 20f,
            IsKilled = isKilled,
            StatusEffectId = statusEffectId,
        };
        session.OnCombatHit(hit);
    }

    private static RemoteEntityView View(MultiplayerSession session) =>
        session.RemoteEntities.Should().ContainSingle(view => view.NetworkId == Attacker).Subject;
}
