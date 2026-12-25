// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The villagers of prompt 186: one look per trade, told apart by the outline, working while they stand.</summary>
public sealed class VillagerArtTests
{
    private const float ArtPixel = 1.5f;

    private static readonly int[] s_archetypes = [205, 206, 207, 208, 209, 212, 203, 213, 214, 216];

    /// <summary>The villagers whose files prompt 186 drew, with their archetype ids.</summary>
    public static TheoryData<string, int> Drawn => new()
    {
        { "village_merchant", 205 },
        { "general_trader", 206 },
        { "ore_broker", 207 },
        { "provisioner", 208 },
        { "scroll_merchant", 209 },
        { "wandering_trader", 212 },
        { "shrine_keeper", 203 },
        { "tower_keeper", 213 },
        { "rift_keeper", 214 },
        { "festival_keeper", 216 },
    };

    [Fact]
    public void Npcs_EveryOneHasARigOfItsOwnAndEveryRigAnNpc()
    {
        using JsonDocument npcs = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "resources", "config", "npcs.json")));
        using JsonDocument catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(ArtRoot(), "catalog.cvg.json")));
        Dictionary<int, string> rigs = catalog.RootElement.GetProperty("npcs").EnumerateArray()
            .ToDictionary(e => e.GetProperty("archetypeId").GetInt32(), e => e.GetProperty("file").GetString()!);
        int[] ids = [.. npcs.RootElement.GetProperty("npcs").EnumerateArray().Select(e => e.GetProperty("archetypeId").GetInt32())];

        rigs.Keys.Should().BeEquivalentTo(ids);
        rigs.Values.Should().OnlyHaveUniqueItems();
        rigs[216].Should().Be("npcs/festival_keeper.cvg.json", "the festival keeper is not drawn as the guard");
    }

    [Fact]
    public void Silhouettes_NoTwoVillagersShareAnOutline()
    {
        List<(string Id, HashSet<(int, int)> Cells)> outlines = [];
        foreach (string file in Directory.GetFiles(Path.Combine(ArtRoot(), "npcs"), "*.cvg.json"))
        {
            using HeadlessGeometry drawn = Draw(Compile(file), Direction8.South, "idle", 0f);
            outlines.Add((Path.GetFileName(file), Cells(drawn)));
        }

        for (int i = 0; i < outlines.Count; i++)
        {
            for (int j = i + 1; j < outlines.Count; j++)
            {
                HashSet<(int, int)> difference = [.. outlines[i].Cells];
                difference.SymmetricExceptWith(outlines[j].Cells);
                difference.Count.Should().BeGreaterThan(20, $"{outlines[i].Id} and {outlines[j].Id} are told apart in solid black");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Drawn))]
    public void Rig_StaysWithinItsBudgetWithNoShadowOfItsOwnAndOnlyIdlesAndWalks(string id, int archetype)
    {
        CompiledVectorRig rig = Rig(archetype);

        rig.Shapes.Count(s => s.Facing is VectorFacingFilter.Any or VectorFacingFilter.South or VectorFacingFilter.NotNorth)
            .Should().BeLessThanOrEqualTo(40, id);
        rig.Shapes.Should().NotContain(s => s.Bone == VectorBoneId.Root, "the ground shadow is the renderer's");
        rig.ClipNames.Should().BeEquivalentTo("idle", "walk");
        VertexCount(rig, Direction8.South).Should().BeLessThanOrEqualTo(1000, id);
    }

    [Theory]
    [MemberData(nameof(Drawn))]
    public void Idle_WorksAtLeastEveryEightSecondsWithItsFeetStill(string id, int archetype)
    {
        CompiledVectorRig rig = Rig(archetype);
        rig.TryGetAnimation("idle", out CompiledVectorAnimation? idle).Should().BeTrue();
        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
        float highest = 0f;

        for (float t = 0f; t < idle!.Duration; t += 0.05f)
        {
            rig.EvaluatePose("idle", "idle", t, isNormalized: false, pose);
            pose[(int)VectorBoneId.LegLeft].Should().Be(BonePose.Identity, $"{id} at {t}");
            pose[(int)VectorBoneId.LegRight].Should().Be(BonePose.Identity, $"{id} at {t}");
            pose[(int)VectorBoneId.Root].Should().Be(BonePose.Identity, $"{id} at {t}");
            highest = MathF.Min(highest, pose[(int)VectorBoneId.Body].Dy);
        }

        highest.Should().BeLessThanOrEqualTo(-1.55f, "a breath lifts the body 1.6 units, more while it works");
        idle.Duration.Should().BeInRange(9f, 14f);
        LongestStillSeconds(rig, idle.Duration).Should().BeLessThanOrEqualTo(8f, id);

        // ReduceMotion holds the first pose, so the tool is in the hand there.
        rig.EvaluatePose("idle", "idle", 0f, isNormalized: false, pose);
        pose[(int)VectorBoneId.Aura].Should().Be(BonePose.Identity, id);
        pose[(int)VectorBoneId.Tail].Should().Be(BonePose.Identity, id);
    }

    [Theory]
    [MemberData(nameof(Drawn))]
    public void Look_DrawsAFaceThatBlinksAndHairUnderTheHeadgear(string id, int archetype)
    {
        CompiledVectorRig rig = Rig(archetype);
        string text = File.ReadAllText(Path.Combine(ArtRoot(), "npcs", $"{id}.cvg.json"));
        using JsonDocument document = JsonDocument.Parse(text);
        if (!document.RootElement.TryGetProperty("look", out JsonElement look))
        {
            id.Should().Be("rift_keeper", "only the masked keeper has no face");
            return;
        }

        using Recoloured eyes = new(text, look.GetProperty("iris").GetString()!);
        using Recoloured hair = new(text, look.GetProperty("hair").GetString()!);

        SamePicture(rig, eyes.Rig).Should().BeFalse($"{id} has eyes of its own colour");
        SamePicture(rig, hair.Rig).Should().BeFalse($"{id} has hair of its own colour");

        // The pose is held still, so only the face changes with the clock.
        VertexColor[] open = Face(rig, 0f);
        Enumerable.Range(1, 600).Any(frame => !Face(rig, frame * 0.01f).SequenceEqual(open))
            .Should().BeTrue($"{id} blinks within six seconds");
    }

    [Fact]
    public void Look_HeadgearIsDrawnAfterTheFaceAndHair()
    {
        string file = Path.Combine(ArtRoot(), "npcs", "village_merchant.cvg.json");
        CompiledVectorRig rig = Compile(file);
        CompiledVectorRig bare = rig.Without(VectorBoneId.Headgear);

        VertexColor[] whole = Vertices(rig);
        VertexColor[] under = Vertices(bare);

        under.Length.Should().BeLessThan(whole.Length);
        whole.Take(under.Length).Should().Equal(under, "everything but the hat, face and hair included, comes before the hat");
    }

    // Vertices of the five villagers prompt 186 did not touch, south, east and north.
    [Theory]
    [InlineData("elder", 726, 657, 649)]
    [InlineData("master_blacksmith", 419, 419, 378)] // 12 fewer: sparks on bones scaled to zero are no longer queued
    [InlineData("village_guard", 655, 528, 555)]
    [InlineData("fortune_teller", 389, 368, 274)]
    [InlineData("auctioneer", 569, 490, 486)]
    public void Rig_WithoutALook_DrawsAsBefore(string id, int south, int east, int north)
    {
        CompiledVectorRig rig = Compile(Path.Combine(ArtRoot(), "npcs", $"{id}.cvg.json"));

        rig.Look.Should().BeNull();
        int[] vertices =
        [
            VertexCount(rig, Direction8.South),
            VertexCount(rig, Direction8.East),
            VertexCount(rig, Direction8.North),
        ];
        vertices.Should().Equal(south, east, north);
    }

    [Fact]
    public void Draw_SixtyVillagersAtNight_AllocatesNothingAndAddsAtMostTheLightLimit()
    {
        VectorArtLibrary art = HeroArt.Library;
        CompiledVectorRig[] rigs = [.. s_archetypes.Select(Rig)];
        RemoteEntityView[] crowd =
        [
            .. Enumerable.Range(0, 60).Select(i => new RemoteEntityView(
                (ulong)(i + 1), EntityKind.Npc, "villager", new Vector2(i * 10f, 0f), default, 8f, 100f, 100f, (ushort)s_archetypes[i % s_archetypes.Length], default)),
        ];
        using HeadlessGeometry geometry = new(ArtPixel);
        List<PointLight> lights = new(128);
        RectangleF view = new(-2000f, -2000f, 4000f, 4000f);

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, frame =>
        {
            for (int i = 0; i < 60; i++)
            {
                geometry.Clear();
                VectorRigRenderer.DrawEntityRig(
                    geometry.Batch, rigs[i % rigs.Length], crowd[i].Position, Direction8.South, "idle", frame / 60f,
                    isNormalized: false, art: art, overlayTime: frame / 60f);
            }

            lights.Clear();
            CreatureLights.Collect(lights, art, crowd, in view, frame / 60f, steady: false);
        });

        window.Bytes.Should().Be(0, window.ToString());
        lights.Should().HaveCount(CreatureLights.MaxLights);
    }

    // A villager's file with one colour of its look changed, beside the file it borrows its walk from.
    private sealed class Recoloured : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("carbon-look-");

        public Recoloured(string text, string colour)
        {
            string file = Path.Combine(_directory.FullName, "changed.cvg.json");
            const string merchant = "village_merchant.cvg.json";
            File.Copy(Path.Combine(ArtRoot(), "npcs", merchant), Path.Combine(_directory.FullName, merchant));
            int look = text.IndexOf("\"look\"", StringComparison.Ordinal);
            int end = text.IndexOf('}', look);
            string changed = text[look..end].Replace(colour, "#01FE02", StringComparison.Ordinal);
            File.WriteAllText(file, string.Concat(text.AsSpan(0, look), changed, text.AsSpan(end)));
            this.Rig = Compile(file);
        }

        public CompiledVectorRig Rig { get; }

        public void Dispose() => _directory.Delete(recursive: true);
    }

    private static float LongestStillSeconds(CompiledVectorRig rig, float duration)
    {
        const float step = 0.25f;
        float longest = 0f;
        float still = 0f;
        int last = 0;
        for (float t = 0f; t < duration * 2f; t += step)
        {
            // The face is drawn at one clock time, so a blink does not count as work.
            using HeadlessGeometry geometry = new(ArtPixel);
            VectorRigRenderer.DrawEntityRig(geometry.Batch, rig, new Vector2(100f, 100f), Direction8.South, "idle", t, isNormalized: false, overlayTime: 0f);
            HashCode hash = default;
            foreach (VertexColor vertex in geometry.Vertices)
            {
                hash.Add(vertex);
            }

            int now = hash.ToHashCode();
            still = now == last ? still + step : 0f;
            longest = MathF.Max(longest, still);
            last = now;
        }

        return longest;
    }

    private static HeadlessGeometry Draw(CompiledVectorRig rig, Direction8 direction, string clip, float time)
    {
        HeadlessGeometry geometry = new(ArtPixel);
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig, new Vector2(100f, 100f), direction, clip, time, isNormalized: false, art: HeroArt.Library, overlayTime: time);
        return geometry;
    }

    // The cells of one art pixel a figure covers: its outline in one bit.
    private static HashSet<(int, int)> Cells(HeadlessGeometry geometry)
    {
        HashSet<(int, int)> cells = [];
        ReadOnlySpan<VertexColor> vertices = geometry.Vertices;
        ReadOnlySpan<ushort> indices = geometry.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            Vector2 a = Position(vertices[indices[i]]);
            Vector2 b = Position(vertices[indices[i + 1]]);
            Vector2 c = Position(vertices[indices[i + 2]]);
            Vector2 min = Vector2.Min(a, Vector2.Min(b, c)) / ArtPixel;
            Vector2 max = Vector2.Max(a, Vector2.Max(b, c)) / ArtPixel;
            for (int y = (int)MathF.Floor(min.Y); y <= (int)max.Y; y++)
            {
                for (int x = (int)MathF.Floor(min.X); x <= (int)max.X; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) * ArtPixel;
                    float u = Cross(b - a, p - a);
                    float v = Cross(c - b, p - b);
                    float w = Cross(a - c, p - c);
                    if ((u >= 0f && v >= 0f && w >= 0f) || (u <= 0f && v <= 0f && w <= 0f))
                    {
                        cells.Add((x, y));
                    }
                }
            }
        }

        return cells;
    }

    private static Vector2 Position(in VertexColor vertex) => new(vertex.Position.X, vertex.Position.Y);

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    private static bool SamePicture(CompiledVectorRig first, CompiledVectorRig second) => Vertices(first).SequenceEqual(Vertices(second));

    private static VertexColor[] Vertices(CompiledVectorRig rig)
    {
        using HeadlessGeometry drawn = Draw(rig, Direction8.South, "idle", 0f);
        return drawn.Vertices.ToArray();
    }

    private static int VertexCount(CompiledVectorRig rig, Direction8 direction)
    {
        using HeadlessGeometry drawn = Draw(rig, direction, "idle", 0f);
        return drawn.VertexCount;
    }

    private static VertexColor[] Face(CompiledVectorRig rig, float clock)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig, new Vector2(100f, 100f), Direction8.South, "idle", 0f, isNormalized: false, art: HeroArt.Library, overlayTime: clock);
        return geometry.Vertices.ToArray();
    }

    private static CompiledVectorRig Rig(int archetype) =>
        HeroArt.Library.TryGetNpc((ushort)archetype, out CompiledVectorRig? rig) ? rig : throw new InvalidOperationException($"no rig {archetype}");

    private static CompiledVectorRig Compile(string file) => CvgBlueprintCompiler.CompileRig(file, "t", 1, "#FFFFFF");

    private static string ArtRoot() => VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found");

    internal static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
