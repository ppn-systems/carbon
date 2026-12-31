// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The biome mood, haze, others' hits, stains and lightning run every frame and allocate nothing.</summary>
public sealed class BiomeAndHitAllocationTests
{
    [Fact]
    public void Frame_InSteadyState_AllocatesNothing()
    {
        BiomeMoodField field = new();
        field.Observe(BiomeKind.LushPlains);
        ImpactPresenter presenter = new() { Targets = new Monsters() };
        DebrisParticleEmitter debris = new();
        StrikeImpactEvent[] hits = [new(2UL, 3UL, new Vector2(1f, 1f), 5f, 50f, false, true, false, false)];
        LightningImpulse impulse = default;

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, frame =>
        {
            const float Dt = 1f / 60f;
            if (field.Advance(Dt))
            {
                field.Observe((frame / 60 % 2) == 0 ? BiomeKind.MistySwamp : BiomeKind.VolcanicAshland);
            }

            BiomeMood mood = field.Current(6f, 0.2f);
            Span<HazePuff> puffs = stackalloc HazePuff[BiomeHaze.MaxPuffs];
            _ = BiomeHaze.Layout(frame * Dt, Vector2.Zero, new Vector2(1280f, 720f), mood.HazeDensity, puffs);
            ActionState idle = default;
            presenter.Step(in idle, Vector2.UnitX, hits, Dt, ImpactFeelOptions.Default, debris);
            debris.Update(Dt);
            _ = impulse.Step(Dt, (uint)(frame / 100), Vector2.Zero, Vector2.Zero, 32f, false);
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    private sealed class Monsters : IImpactTargets
    {
        public bool TryResolve(in StrikeImpactEvent hit, out ImpactTarget target)
        {
            target = new ImpactTarget(ImpactMaterial.Slime, Vector2.UnitX, 8f);
            return true;
        }
    }
}
