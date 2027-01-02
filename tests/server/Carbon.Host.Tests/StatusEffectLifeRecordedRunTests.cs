// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Combat.Events;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The recorded life of every timed shipped effect: applied again and again, at rising and falling levels and by two
/// casters, and stepped to expiry. After each step: the pulses, the folded numbers, both masks, the saved text and the
/// owner's list.
/// </summary>
public sealed class StatusEffectLifeRecordedRunTests
{
    [Theory]
    [InlineData(0f, "0DEA6207DF501912D38BAE3C4541CC91DA2DFC285D1C10BDE06FB8FD2B970A55")]
    [InlineData(5000f, "773087FBF4A76AFFBF9EA18184C180EB5F58A865591C21168CEB5DF5861E87F3")]
    public void EveryTimedEffect_AppliedAndRunOut_KeepsTheRecordedLife(float percentHealthBase, string expected)
    {
        StatusRig rig = new(entropyLabel: 3UL);
        Entity first = rig.Simulation.SpawnEntity(new System.Numerics.Vector2(40f, 0f), radius: 4f);
        Entity second = rig.Simulation.SpawnEntity(new System.Numerics.Vector2(80f, 0f), radius: 4f);
        rig.Buffer.PercentHealthBase = percentHealthBase;
        StatusEffectDefinition[] timed = [.. rig.Service.Catalog.Effects.Where(d => d.Derived == StatusDerivation.None)];
        StringBuilder life = new();
        ulong tick = 0UL;
        int applications = 0;

        foreach ((byte level, bool fromSecond) in new (byte, bool)[] { (1, false), (3, true), (5, false), (2, true), (1, false), (5, true), (5, false) })
        {
            for (int i = 0; i < timed.Length; i++)
            {
                applications++;
                rig.Buffer.LastBlow = 3f + (applications % 17);
                bool changed = rig.Service.Apply(
                    rig.Player,
                    new StatusApplication(
                        timed[i],
                        fromSecond ? second : first,
                        fromSecond ? StatusSource.Skill : StatusSource.Monster,
                        (ushort)(100 + (applications % 5)),
                        DurationSeconds: 2f + (applications % 7),
                        Stacks: (byte)(1 + (applications % 3 == 0 ? 1 : 0)),
                        Level: level));
                _ = life.Append(CultureInfo.InvariantCulture, $"+{timed[i].Key} L{level} {changed}\n");
                Step(rig, first, ref tick, life);
            }
        }

        for (int i = 0; i < 600 && rig.Buffer.Count > 0; i++)
        {
            Step(rig, first, ref tick, life);
        }

        rig.Buffer.Count.Should().Be(0, "every effect ran out");
        life.ToString().Should().Contain("p1:a:").And.Contain("p13:b:");
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(life.ToString()))).Should().Be(expected);
    }

    private static void Step(StatusRig rig, Entity first, ref ulong tick, StringBuilder life)
    {
        tick++;
        float health = tick % 50UL == 0UL ? 0.5f : 100f;
        rig.Simulation.Entities.SetHealth(rig.Player, new HealthComponent(health, 100f));
        rig.Simulation.Events.Clear<StatusPulseEvent>();
        rig.Simulation.Events.Clear<EntityKilledEvent>();
        rig.Simulation.Events.Clear<DamageEvent>();
        rig.Simulation.Tick(new FixedTickArgs(tick, 1f / 30f, tick / 30d));

        ReadOnlySpan<StatusPulseEvent> pulses = rig.Simulation.Events.Read<StatusPulseEvent>();
        for (int i = 0; i < pulses.Length; i++)
        {
            StatusPulseEvent pulse = pulses[i];
            _ = life.Append(
                CultureInfo.InvariantCulture,
                $"p{pulse.EffectId}:{(pulse.Caster == first ? 'a' : 'b')}:{pulse.TotalMagnitude}:{pulse.Lethal}:{pulse.Level}:{pulse.IsPercentMaxHealth}:{pulse.Cap}:{pulse.Applied};");
        }

        StatusEffectBuffer buffer = rig.Buffer;
        _ = life.Append(
            CultureInfo.InvariantCulture,
            $"|{buffer.MoveSpeedScale}:{buffer.HealthRegenMultiplier}:{buffer.StaminaRegenMultiplier}:{buffer.DamageDealtMultiplier}:{buffer.ViewRadiusMultiplier}:{buffer.HarvestYieldMultiplier(rig.Service.Catalog)}");
        _ = life.Append(CultureInfo.InvariantCulture, $"|{buffer.ActiveControlMask}|{buffer.ActiveVisualMask}|{rig.SavedText()}|");
        List<StatusEffectEntry> list = [];
        rig.OwnerList.Collect(rig.Player, rig.Needs, list);
        foreach (StatusEffectEntry entry in list)
        {
            _ = life.Append(CultureInfo.InvariantCulture, $"{entry}");
        }

        _ = life.Append('\n');
    }
}
