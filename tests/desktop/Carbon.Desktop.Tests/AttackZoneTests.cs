// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Each way of striking has its mark on the ground (ADR-158).</summary>
public sealed class AttackZoneTests
{
    private const float Pixel = 1.5f;
    private static readonly Vector2 s_feet = new(100f, 100f);

    [Fact]
    public void A_volley_shows_its_outer_lines_where_the_shots_fly()
    {
        const float Half = 24f * MathF.PI / 180f;
        AttackPhaseView one = new(AttackKind.Projectile, AttackPhase.Windup, 0.5f, s_feet + new Vector2(150f, 0f), Vector2.UnitX, 0f, 0f, AttackAreaShape.Circle);

        IReadOnlyList<VertexColor> single = Draw(one);
        IReadOnlyList<VertexColor> fan = Draw(one with { HalfAngleRadians = Half });

        Vector2 upper = s_feet + (new Vector2(MathF.Cos(Half), -MathF.Sin(Half)) * 100f);
        Vector2 lower = s_feet + (new Vector2(MathF.Cos(Half), MathF.Sin(Half)) * 100f);
        Near(fan, upper).Should().BeTrue();
        Near(fan, lower).Should().BeTrue();
        Near(single, upper).Should().BeFalse();
        Near(single, lower).Should().BeFalse();
        fan.Where(v => MathF.Abs(v.Position.Y - s_feet.Y) > 20f).Max(v => Vector2.Distance(v.Position, s_feet)).Should().BeApproximately(150f, 8f, "the outer lines are as long as the middle one");
    }

    // A dash lies within one gap of any place on the line.
    private static bool Near(IReadOnlyList<VertexColor> drawn, Vector2 place) => drawn.Any(v => Vector2.Distance(v.Position, place) <= 4f * Pixel);

    private static IReadOnlyList<VertexColor> Draw(AttackPhaseView view, bool plain = false)
    {
        using GeometryCapture capture = new();
        return capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            AttackTelegraphRenderer.Draw(batch, s_feet, in view, 0f, null, default, plain);
        });
    }
}
