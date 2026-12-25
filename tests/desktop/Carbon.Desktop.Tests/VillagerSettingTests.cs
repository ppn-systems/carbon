// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What stands around the villagers: the festival decorations of the hub and the ring their tools are drawn with.</summary>
public sealed class VillagerSettingTests
{
    [Fact]
    public void FestivalDecorations_StandOnNoPersonStructureOrPropOfTheHub()
    {
        string resources = Path.Combine(VillagerArtTests.RepoRoot(), "resources");
        using JsonDocument festival = JsonDocument.Parse(File.ReadAllText(Path.Combine(resources, "config", "festival.json")));
        using JsonDocument map = JsonDocument.Parse(File.ReadAllText(Path.Combine(resources, "maps", "skyhaven.json")));
        JsonElement hub = map.RootElement;
        int originX = hub.GetProperty("originX").GetInt32();
        int originY = hub.GetProperty("originY").GetInt32();
        HashSet<(int, int)> people = [.. hub.GetProperty("npcs").EnumerateArray().Select(n => (n.GetProperty("tileX").GetInt32(), n.GetProperty("tileY").GetInt32()))];
        people.Add((festival.RootElement.GetProperty("keeperTileX").GetInt32(), festival.RootElement.GetProperty("keeperTileY").GetInt32()));

        foreach (JsonElement season in festival.RootElement.GetProperty("festivals").EnumerateArray())
        {
            foreach (JsonElement decoration in season.GetProperty("decorations").EnumerateArray())
            {
                int x = decoration.GetProperty("x").GetInt32();
                int y = decoration.GetProperty("y").GetInt32();
                string where = $"{season.GetProperty("season")} decoration at {x},{y}";

                people.Should().NotContain((x, y), where);
                hub.GetProperty("structureRows")[y - originY].GetString()![x - originX].Should().Be('.', where);
                hub.GetProperty("propRows")[y - originY].GetString()![x - originX].Should().Be('.', where);
            }
        }
    }

    [Fact]
    public void Ring_WithTwoRadii_IsDrawnAsAnEllipse()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """
                { "designHeight": 34, "worldHeight": 34, "bonePivots": {},
                  "shapes": [ { "kind": "ring", "bone": "body", "x": 0, "y": 0, "rx": 11, "ry": 4, "thickness": 1, "color": "#FFFFFF" } ],
                  "animations": { "idle": { "duration": 1, "loop": true, "keyframes": [ { "t": 0, "bones": {} } ] } } }
                """);
            CompiledVectorRig rig = CvgBlueprintCompiler.CompileRig(file, "ring", 1, "#FFFFFF");
            using HeadlessGeometry geometry = new();

            VectorRigRenderer.DrawEntityRig(geometry.Batch, rig, new Vector2(100f, 100f), Direction8.South, "idle", 0f, isNormalized: false);

            float left = float.MaxValue, right = float.MinValue, top = float.MaxValue, bottom = float.MinValue;
            foreach (VertexColor vertex in geometry.Vertices)
            {
                left = MathF.Min(left, vertex.Position.X);
                right = MathF.Max(right, vertex.Position.X);
                top = MathF.Min(top, vertex.Position.Y);
                bottom = MathF.Max(bottom, vertex.Position.Y);
            }

            // Sixteen outer and sixteen inner corners, each shared by the two quads beside it: no wedge between segments.
            geometry.Vertices.ToArray().Select(v => (v.Position.X, v.Position.Y)).Distinct().Should().HaveCount(32);
            ((right - left) / 2f).Should().BeApproximately(11.5f, 0.6f);
            ((bottom - top) / 2f).Should().BeApproximately(4.5f, 0.6f);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
