// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS.Systems;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Creatures.Tests;

/// <summary>
/// A heavy blow can be left (ADR-158): a hero who stands where the blow is worst and starts 0.2 s after the last word
/// about its place gets out by the shortest way.
/// </summary>
public sealed class MonsterBlowEscapeTests(ITestOutputHelper output)
{
    private const int ReactionTicks = 6; // 0.2 s
    private const float HeavySwing = 1.3f;

    [Fact]
    public void Every_heavy_attack_of_every_monster_can_be_left()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        List<string> caught = [];
        StringBuilder table = new("| Monster | # | Way | Ticks from the last word to the hit | Seconds needed to leave |\n| :--- | ---: | :--- | ---: | ---: |\n");
        int attacks = 0;
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            catalog.TryGetIndex(def.Id, out ushort index);
            catalog.GetAttackProfileRange(index, out ushort first, out int count);
            for (int a = 0; a < count; a++)
            {
                attacks++;
                AttackProfile profile = catalog.AttackProfiles[first + a];
                Way way = WayOf(in profile);
                float distance = float.Lerp(MathF.Max(profile.MinRange, def.Radius + BlowTrial.HeroRadius), profile.MaxRange, 0.5f);

                // A hero who runs across the aim, to see when the place is last told.
                BlowTrial runner = new BlowTrial(in profile, def.Radius, distance).Run(new Vector2(0f, MovementSystem.BaseWalkSpeed), 0);
                int word = runner.LastWordAboutThePlace();
                int hit = runner.HitTick ?? (int)(profile.WindupTicks + profile.TravelTicks);
                float speed = way == Way.Swing ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed;
                (float standsAt, float needs, Vector2[] ways) = Worst(way, in profile, def.Radius);
                bool judged = way != Way.Shot && (way != Way.Swing || profile.DamageMultiplier >= HeavySwing);
                table.Append(CultureInfo.InvariantCulture, $"| `{def.Id}` | {a} | {way} | {hit - word} | {(judged ? ((needs / speed) + 0.2f).ToString("0.00", CultureInfo.InvariantCulture) : "-")} |\n");
                if (!judged)
                {
                    continue;
                }

                if (!this.Leaves(in profile, def.Radius, standsAt, ways, speed))
                {
                    caught.Add($"{def.Id} #{a} ({way}, reach {profile.AreaRadius}, wind-up {profile.WindupTicks})");
                }
            }
        }

        output.WriteLine(table.ToString());
        attacks.Should().BeGreaterThanOrEqualTo(144);
        caught.Should().BeEmpty("a hero who starts 0.2 s after the last word about a heavy blow gets out of it");
    }

    private bool Leaves(in AttackProfile profile, float attackerRadius, float standsAt, Vector2[] ways, float speed)
    {
        // Where the hero stands is where the blow goes; a mark on the ground is laid where the hero is.
        foreach (Vector2 way in ways)
        {
            float distance = standsAt > 0f ? standsAt : float.Lerp(MathF.Max(profile.MinRange, attackerRadius + BlowTrial.HeroRadius), profile.MaxRange, 0.5f);
            BlowTrial standing = new BlowTrial(in profile, attackerRadius, distance).Run(Vector2.Zero, 0);
            int word = standing.LastWordAboutThePlace();
            BlowTrial leaving = new BlowTrial(in profile, attackerRadius, distance).Run(way * speed, word + ReactionTicks);
            if (leaving.HitTick is null)
            {
                return true;
            }
        }

        return false;
    }

    // The deepest place of the zone, how far it is to get out from there, and the shortest ways out.
    private static (float StandsAt, float Needs, Vector2[] Ways) Worst(Way way, in AttackProfile profile, float attackerRadius)
    {
        if (way == Way.Slam)
        {
            return (0.5f, profile.AreaRadius + BlowTrial.HeroRadius, [Vector2.UnitX]);
        }

        bool wedge = way == Way.Swing || (way == Way.Spell && profile.Shape == AttackAreaShape.Cone);
        if (!wedge)
        {
            return (0f, profile.AreaRadius + BlowTrial.HeroRadius, [Vector2.UnitY, Vector2.UnitX]);
        }

        // The middle of the largest circle inside the wedge, or as near as the body of the attacker lets a hero stand.
        float sine = MathF.Sin(MathF.Min(profile.HalfAngleRadians, MathF.PI / 2f));
        float standsAt = MathF.Max(profile.AreaRadius / (1f + sine), MathF.Min(profile.AreaRadius, attackerRadius + BlowTrial.HeroRadius));
        float aside = (standsAt * sine) + BlowTrial.HeroRadius;
        float back = profile.AreaRadius - standsAt + BlowTrial.HeroRadius;
        Vector2 side = profile.HalfAngleRadians < MathF.PI / 2f
            ? new Vector2(-MathF.Sin(profile.HalfAngleRadians), MathF.Cos(profile.HalfAngleRadians))
            : -Vector2.UnitX;
        return (standsAt, MathF.Min(aside, back), [side, Vector2.UnitX]);
    }

    private static Way WayOf(in AttackProfile profile) => profile.Kind switch
    {
        AttackKind.Melee => profile.Kind.IsSlam(profile.HalfAngleRadians) ? Way.Slam : Way.Swing,
        AttackKind.Projectile => Way.Shot,
        AttackKind.Leap => Way.Leap,
        AttackKind.Spell or _ => Way.Spell,
    };

    private enum Way
    {
        Swing,
        Slam,
        Shot,
        Spell,
        Leap,
    }
}
