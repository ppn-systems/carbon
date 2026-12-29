// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Growth;
using Carbon.Creatures;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-021: the kind of a monster's blow and what of it reaches the player.</summary>
public sealed class IncomingDamageTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();
    private static readonly CreatureContent s_creatures = CreatureContent.LoadDefault();

    [Fact]
    public void KindOfMonsterBlow_CasterSpellAndBolt_AreMagicalOthersPhysical()
    {
        ProgressionFixture f = new();
        ushort shaman = Archetype("orc_shaman");
        ushort slime = Archetype("wild_slime");

        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Spell).Should().Be(DamageKind.Magical);
        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Projectile).Should().Be(DamageKind.Magical);
        f.Incoming.KindOfMonsterBlow(shaman, AttackKind.Melee).Should().Be(DamageKind.Physical);
        f.Incoming.KindOfMonsterBlow(Archetype("skeleton_archer"), AttackKind.Projectile).Should().Be(DamageKind.Physical, "arrows are physical");
        f.Incoming.KindOfMonsterBlow(slime, AttackKind.Leap).Should().Be(DamageKind.Physical);
    }

    [Fact]
    public void Resolve_ManyHits_DodgesAtTheEvasionRateAndMitigatesTheRest()
    {
        ProgressionFixture f = new(potential: 100_000UL);
        f.Attributes.TryAllocate(f.Player, PrimaryAttributeId.Defense, 20).Should().Be(OpStatus.Ok);
        f.Player.Stats = f.Player.Stats with { Evasion = 100f };
        DerivedCharacterStats stats = f.Player.Stats;
        float chance = s_config.Mitigation.GetEvasionChance(in stats, 60);
        float expectedHit = s_config.Mitigation.Mitigate(500f, DamageKind.Physical, in stats, 60);
        chance.Should().BeGreaterThan(0.05f);

        int dodges = 0;
        const int Hits = 20_000;
        for (int i = 0; i < Hits; i++)
        {
            float dealt = f.Incoming.Resolve(f.Player, 500f, DamageKind.Physical, 60, out bool dodged);
            if (dodged)
            {
                dodges++;
                dealt.Should().Be(0f);
            }
            else
            {
                dealt.Should().Be(expectedHit);
            }
        }

        (dodges / (float)Hits).Should().BeApproximately(chance, 0.015f);
        expectedHit.Should().BeLessThan(500f);
    }

    [Fact]
    public void Resolve_InvulnerablePlayer_AvoidsTheHit()
    {
        ProgressionFixture f = new();
        f.Simulation.Entities.SetComponent(f.Player.Entity, new CombatStateComponent(CrowdControlMask.Invulnerable));

        float dealt = f.Incoming.Resolve(f.Player, 80f, DamageKind.Physical, 10, out bool avoided);

        avoided.Should().BeTrue("monster hits on players go through CombatDamage.TryResolve too (audit DOM-1)");
        dealt.Should().Be(0f);
    }

    [Fact]
    public void Resolve_SameNonce_IsDeterministic()
    {
        ProgressionFixture a = new();
        ProgressionFixture b = new();
        a.Player.Stats = a.Player.Stats with { Evasion = 0.25f };
        b.Player.Stats = b.Player.Stats with { Evasion = 0.25f };

        for (int i = 0; i < 200; i++)
        {
            float x = a.Incoming.Resolve(a.Player, 100f, DamageKind.Magical, 40, out bool dodgedA);
            float y = b.Incoming.Resolve(b.Player, 100f, DamageKind.Magical, 40, out bool dodgedB);
            dodgedA.Should().Be(dodgedB);
            x.Should().Be(y);
        }
    }

    private static ushort Archetype(string id) =>
        s_creatures.Catalog.GetDefinition(s_creatures.Catalog.GetIndex(id)).ArchetypeId;
}
