// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the head of a running rig lands: ahead of where it stands, whichever way it runs (prompt 322).</summary>
public sealed class RunLeanTests
{
    [Theory]
    [InlineData(Direction8.East, 1f)]
    [InlineData(Direction8.West, -1f)]
    public void DrawEntityRig_RunLean_PutsTheHeadForward(Direction8 direction, float forward)
    {
        float standing = HeadX(direction, runLean: 0f);

        float running = HeadX(direction, runLean: 1f);

        ((running - standing) * forward).Should().BeGreaterThan(1f);
    }

    // The mean X of what is drawn highest, which is the top of the head.
    private static float HeadX(Direction8 direction, float runLean)
    {
        using HeadlessGeometry geometry = new();
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch,
            HeroArt.Rig("base_hero.cvg.json"),
            new Vector2(100f, 100f),
            direction,
            "walk",
            0.2f,
            isNormalized: false,
            layers: new RigPoseLayers { RunLean = runLean });

        float top = float.MaxValue;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            top = MathF.Min(top, vertex.Position.Y);
        }

        float sum = 0f;
        int count = 0;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            if (vertex.Position.Y <= top + 3f)
            {
                sum += vertex.Position.X;
                count++;
            }
        }

        return sum / count;
    }
}
