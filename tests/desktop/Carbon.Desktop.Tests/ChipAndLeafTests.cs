// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a blow throws off a body and what a potion shows.</summary>
public sealed class ChipAndLeafTests
{
    private const float ArtPixel = 1.5f;

    [Fact]
    public void A_chip_of_a_strike_lies_on_whole_art_pixels()
    {
        CombatFeedbackTracker chips = new();
        chips.SpawnStrikeBurst(new Vector2(101.3f, 77.7f), Vector2.UnitX, ImpactMaterial.Stone, 1f);
        using HeadlessGeometry geometry = new(ArtPixel);

        chips.DrawDebrisParticles(geometry.Batch);

        geometry.VertexCount.Should().BePositive();
        foreach (VertexColor vertex in geometry.Vertices)
        {
            (vertex.Position.X / ArtPixel).Should().BeApproximately(MathF.Round(vertex.Position.X / ArtPixel), 0.001f);
            (vertex.Position.Y / ArtPixel).Should().BeApproximately(MathF.Round(vertex.Position.Y / ArtPixel), 0.001f);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_hit_on_the_hero_throws_chips(bool blow)
    {
        ImpactPresenter presenter = new();
        CombatFeedbackTracker chips = new();
        StrikeImpactEvent hit = new(5UL, 1UL, new Vector2(100f, 100f), 8f, 100f, false, false, IsLocalAttacker: false, IsLocalVictim: true, IsPulse: !blow);

        presenter.Step(default, Vector2.UnitX, [hit], 0.016f, default, chips);

        chips.LiveParticleCount.Should().Be(blow ? (int)MathF.Round(9f * ImpactPresenter.OtherBurstScale) : 0, "a pulse of bleeding throws nothing");
    }

    [Fact]
    public void A_potion_lets_leaves_rise()
    {
        PotionLeaves leaves = new();
        CombatFeedbackEvent heal = new(Vector2.Zero, 20f, IsCritical: false, IsHeal: true, IsLocalVictim: true, TargetNetworkId: 1UL);

        leaves.Note(in heal, default, []);
        leaves.Rising.Should().Be(1);
        leaves.Update(PotionLeaves.Seconds);
        leaves.Rising.Should().Be(0);

        ActionState casting = new(ActionAnimationKind.SelfAura, 0.5f, 0.4f, Vector2.UnitY, 0U, 0);
        leaves.Note(in heal, in casting, []);
        leaves.Rising.Should().Be(0, "the heal skill shows its own leaves");

        CombatFeedbackEvent gain = heal with { Label = "+3 wood" };
        leaves.Note(in gain, default, []);
        leaves.Rising.Should().Be(0, "a gain is no heal");
    }
}
