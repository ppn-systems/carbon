// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every sign on a body can be told from the others, also with no colour to go by.</summary>
public sealed class StatusSignTests
{
    private const float Pixel = 1f;

    private static readonly StatusEffectCatalog s_shipped = StatusEffectLoader.ShippedDefaults();

    [Theory]
    [InlineData("weakness", ActorVisualEffectMask.Weakened)]
    [InlineData("blindness", ActorVisualEffectMask.Blinded)]
    public void Weakness_and_blindness_of_another_player_are_seen(string key, ActorVisualEffectMask bit)
    {
        using GeometryCapture capture = new();
        ActorVisualEffectMask told = s_shipped.Effects.Single(effect => effect.Key == key).VisualMask;

        told.Should().Be(bit, "the others are told of it");
        BodySigns signs = new();
        signs.Advance(1f);
        Cells(capture, signs.Of(7UL, told)).Should().NotBeEmpty("and they draw it");
    }

    [Fact]
    public void Every_sign_differs_in_one_ink()
    {
        using GeometryCapture capture = new();
        ActorVisualEffectMask[] each = [.. Enum.GetValues<ActorVisualEffectMask>()
            .Where(one => one != 0 && (ActorStatusPainter.Glyphs & one) == one)];
        each.Should().HaveCount(7);

        string[] shapes = [.. each.Select(one => Shape(Cells(capture, SignLevels.Whole(one))))];

        shapes.Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
    }

    [Theory]
    [InlineData(ActorVisualEffectMask.Burning)]
    [InlineData(ActorVisualEffectMask.Poisoned)]
    [InlineData(ActorVisualEffectMask.Bleeding)]
    [InlineData(ActorVisualEffectMask.Frostbite)]
    [InlineData(ActorVisualEffectMask.Stunned)]
    [InlineData(ActorVisualEffectMask.Weakened)]
    public void A_sign_never_stands_over_the_face(ActorVisualEffectMask effect)
    {
        using GeometryCapture capture = new();
        SignLevels levels = SignLevels.Whole(effect);

        // Two seconds of play at the art pixel of 720p, on a hero of radius 7 and height 35 whose face these bounds hold.
        for (int step = 0; step < 40; step++)
        {
            float time = step * 0.05f;
            IReadOnlyList<VertexColor> drawn = capture.Draw(batch =>
            {
                batch.MinLineThickness = 1.5f;
                ActorStatusPainter.Draw(batch, new Vector2(0f, 0f), 7f, 35f, in levels, time, 5);
            });

            for (int quad = 0; quad < drawn.Count / 4; quad++)
            {
                VertexColor[] corners = [.. drawn.Skip(quad * 4).Take(4)];
                bool onFace = corners.Min(v => v.Position.X) < 6f && corners.Max(v => v.Position.X) > -6f
                    && corners.Min(v => v.Position.Y) < -23f && corners.Max(v => v.Position.Y) > -32f;

                onFace.Should().BeFalse("{0} at {1} s would hide the face", effect, time);
            }
        }
    }

    // The pixels a sign covers on a figure, each dark (the outline) or light (any colour): what one ink shows.
    private static Dictionary<(int X, int Y), bool> Cells(GeometryCapture capture, SignLevels levels)
    {
        IReadOnlyList<VertexColor> drawn = capture.Draw(batch =>
        {
            batch.MinLineThickness = Pixel;
            ActorStatusPainter.DrawBehind(batch, new Vector2(100f, 100f), 7f, 35f, in levels, 0f, 5);
            ActorStatusPainter.Draw(batch, new Vector2(100f, 100f), 7f, 35f, in levels, 0f, 5);
        });

        uint outline = GeometryCapture.Packed(new ColorRgba(15, 23, 42, 235));
        Dictionary<(int, int), bool> cells = [];
        for (int quad = 0; quad < drawn.Count / 4; quad++)
        {
            IEnumerable<VertexColor> corners = drawn.Skip(quad * 4).Take(4);
            for (int x = (int)MathF.Round(corners.Min(v => v.Position.X)); x < (int)MathF.Round(corners.Max(v => v.Position.X)); x++)
            {
                for (int y = (int)MathF.Round(corners.Min(v => v.Position.Y)); y < (int)MathF.Round(corners.Max(v => v.Position.Y)); y++)
                {
                    cells[(x, y)] = drawn[quad * 4].Color != outline;
                }
            }
        }

        return cells;
    }

    // A sign's first glyph wherever it stands: the cells that touch its topmost one, dark and light.
    private static string Shape(Dictionary<(int X, int Y), bool> cells)
    {
        if (cells.Count == 0)
        {
            return string.Empty;
        }

        Queue<(int X, int Y)> open = new();
        open.Enqueue(cells.Keys.OrderBy(c => c.Y).ThenBy(c => c.X).First());
        HashSet<(int X, int Y)> glyph = [open.Peek()];
        while (open.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int X, int Y) next in new[] { (at.X - 1, at.Y), (at.X + 1, at.Y), (at.X, at.Y - 1), (at.X, at.Y + 1) })
            {
                if (cells.ContainsKey(next) && glyph.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        int left = glyph.Min(c => c.X);
        int top = glyph.Min(c => c.Y);
        return string.Join(';', glyph.Select(c => (c.X - left, c.Y - top, cells[c])).Order());
    }
}
