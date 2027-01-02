// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.Effects.Forge;
using Carbon.App.Rendering.Effects.Forge.Outcomes;
using Carbon.App.Rendering.Effects.Forge.Sculpting;
using Carbon.App.VectorArt.Compiled;
using Carbon.Contracts.Items.Forge;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SmithStagePictureTests
{
    [Fact]
    public void Draw_EveryItemAtEveryMoment_StaysInsideTheStage()
    {
        using HeadlessGeometry geometry = new();
        EnhancementOutcome[] outcomes = Enum.GetValues<EnhancementOutcome>();
        foreach ((uint id, CompiledItemVectorArt item) in SmithStageShots.Items())
        {
            // One effect for each outcome reads the item once: fresh at the first moment, then reused for the others.
            ForgeEnhancementVfx[] forges = Array.ConvertAll(outcomes, static _ => new ForgeEnhancementVfx());
            RepairVfx work = new();
            RepairVfx done = new();
            for (float time = 0f; time < 1.6f; time += SmithStageShots.Frame * 9f)
            {
                for (int k = 0; k < outcomes.Length; k++)
                {
                    EnhancementOutcome outcome = outcomes[k];
                    SmithStageShots.Forge(geometry, forges[k], item, outcome, time, SmithStageShots.Full);
                    Outside(geometry).Should().BeNull($"item {id}, {outcome} at {time:F2} s stays on the stage");
                    geometry.Clear();
                }

                SmithStageShots.Repair(geometry, work, item, done: false, time, SmithStageShots.Full);
                SmithStageShots.Repair(geometry, done, item, done: true, time, SmithStageShots.Full);
                Outside(geometry).Should().BeNull($"item {id}, the repair at {time:F2} s stays on the stage");
                geometry.Clear();
            }
        }
    }

    [Fact]
    public void Offset_PiecesOfEveryItem_LandOnTheStage()
    {
        ItemCells cells = new();
        ItemPieces pieces = new();
        foreach ((uint id, CompiledItemVectorArt item) in SmithStageShots.Items())
        {
            ItemRasterizer.Rasterize(cells, item, SmithStageShots.Level);
            pieces.Cut(cells);
            SmithAnchors at = SmithAnchors.For(cells);
            for (int i = 0; i < pieces.Count; i++)
            {
                ItemPieces.Piece piece = pieces[i];
                for (float age = 0f; age < 1.6f; age += SmithStageShots.Frame)
                {
                    (int x, int y) = PieceFlight.Offset(i, in piece, in at, 80, age);
                    string because = $"item {id}, piece {i} at {age:F2} s";
                    (at.ItemColumn + piece.Left + x).Should().BeGreaterThanOrEqualTo(0, because);
                    (at.ItemColumn + piece.Right + x).Should().BeLessThanOrEqualTo(80, because);
                    (at.ItemRow + piece.Top + y).Should().BeGreaterThanOrEqualTo(0, because);
                    (at.ItemRow + piece.Bottom + y).Should().BeLessThanOrEqualTo(70, because);
                }
            }
        }
    }

    [Fact]
    public void RowFor_TheHammerOverEveryItem_StaysUnderTheTopOfTheStage()
    {
        ItemCells cells = new();
        foreach ((uint id, CompiledItemVectorArt item) in SmithStageShots.Items())
        {
            ItemRasterizer.Rasterize(cells, item, SmithStageShots.Level);
            int contact = SmithAnchors.For(cells).ContactRow;
            foreach (HammerPose pose in Enum.GetValues<HammerPose>())
            {
                (SmithHand.RowFor(pose, contact) + HammerArt.TopOf(pose)).Should().BeGreaterThanOrEqualTo(0, $"item {id}, {pose}");
            }
        }
    }

    [Fact]
    public void Draw_EveryPhaseInSteadyState_AllocatesNothing()
    {
        using HeadlessGeometry geometry = new();
        CompiledItemVectorArt sword = SmithStageShots.Sword();
        SmithStageFrame frame = SmithStageShots.Of(sword, SmithStageShots.Full);
        ForgeEnhancementVfx idle = new();
        ForgeEnhancementVfx[] forges = [new(), new(), new(), new(), new()];
        EnhancementOutcome[] outcomes = Enum.GetValues<EnhancementOutcome>();
        RepairVfx work = new();
        RepairVfx done = new();

        AllocationResult result = AllocationProbe.Measure(120, 240, i =>
        {
            float time = i % 96 * SmithStageShots.Frame;
            idle.Draw(geometry.Batch, in frame);
            for (int k = 0; k < forges.Length; k++)
            {
                forges[k].Preview(outcomes[k], time, freeze: true);
                forges[k].Draw(geometry.Batch, in frame);
                geometry.Clear();
            }

            work.Preview(false, 0.3f, 1f, time, freeze: true);
            work.Draw(geometry.Batch, in frame);
            done.Preview(true, 0.3f, 1f, time, freeze: true);
            done.Draw(geometry.Batch, in frame);
            geometry.Clear();
        });

        result.Bytes.Should().Be(0, result.ToString());
    }

    // The first corner drawn off the stage, or null.
    private static string? Outside(HeadlessGeometry geometry)
    {
        foreach (VertexColor vertex in geometry.Vertices)
        {
            float x = vertex.Position.X - SmithStageShots.Stage.X;
            float y = vertex.Position.Y - SmithStageShots.Stage.Y;
            if (x < 0f || y < 0f || x > SmithStageShots.Stage.Width || y > SmithStageShots.Stage.Height)
            {
                return $"({x}, {y})";
            }
        }

        return null;
    }
}
