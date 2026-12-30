// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The villagers: one look per trade, told apart by the outline, working while they stand, with a lamp each.</summary>
public sealed class VillagerArtTests
{
    private static readonly ChunkWorld2D s_ground = FlatGround.Plain(8);

    private const float ArtPixel = 1.5f;

    private const ushort Guard = 201;

    private static readonly int[] s_archetypes = [201, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216];

    /// <summary>Every villager, with its archetype id.</summary>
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
        { "village_guard", 201 },
        { "master_blacksmith", 204 },
        { "fortune_teller", 210 },
        { "auctioneer", 211 },
        { "elder", 215 },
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

    [Fact]
    public void Every_villager_has_a_lamp_and_a_loop_with_rests()
    {
        foreach (int archetype in s_archetypes)
        {
            CompiledVectorRig rig = Rig(archetype);
            rig.TryGetAnimation("idle", out CompiledVectorAnimation? idle).Should().BeTrue();

            rig.Lights.Should().NotBeEmpty($"villager {archetype} carries a lamp");
            idle!.Duration.Should().BeInRange(9f, 14f, $"villager {archetype}");
            LongestRestSeconds(rig, idle.Duration).Should().BeLessThanOrEqualTo(8f, $"villager {archetype} does not rest for long");
        }

        // The five that learned to work with their own hands rest between two pieces of work.
        foreach (int archetype in (int[])[Guard, 204, 210, 211, 215])
        {
            CompiledVectorRig rig = Rig(archetype);
            rig.TryGetAnimation("idle", out CompiledVectorAnimation? idle).Should().BeTrue();
            LongestRestSeconds(rig, idle!.Duration).Should().BeInRange(3f, 8f, $"villager {archetype} rests");
        }
    }

    [Fact]
    public void The_guard_carries_the_lantern_only_after_dark()
    {
        CompiledVectorRig guard = Rig(Guard);

        guard.Night.Should().NotBeNull();
        foreach (string clip in (string[])["idle", "walk"])
        {
            using HeadlessGeometry day = Draw(guard, Direction8.South, clip, 0f);
            using HeadlessGeometry night = Draw(guard, Direction8.South, clip, 0f, RigOverlay.AfterDark);
            night.Vertices.SequenceEqual(day.Vertices).Should().BeFalse($"the lantern is in the hand while it does {clip}");
        }

        Vector2 worn = LightOf(afterDark: false);
        Vector2 held = LightOf(afterDark: true);
        held.X.Should().BeGreaterThan(worn.X, "the light goes from the belt to the lantern held out");
        foreach (int other in s_archetypes.Where(a => a != Guard))
        {
            Rig(other).Night.Should().BeNull($"nobody else changes by night, villager {other} included");
        }
    }

    [Fact]
    public void The_smiths_sparks_are_left_out_on_Low_and_with_Reduce_Motion()
    {
        CompiledVectorRig smith = Rig(204);
        smith.LowShapes.Length.Should().BeLessThan(smith.Shapes.Length, "the Low preset draws no sparks");

        // Reduce Motion holds the first pose, where the sparks are scaled to nothing and queue no vertex.
        using HeadlessGeometry full = Draw(smith, Direction8.South, "idle", 0f);
        using HeadlessGeometry without = Draw(smith.Without(VectorBoneId.Cape), Direction8.South, "idle", 0f);
        full.VertexCount.Should().Be(without.VertexCount);
    }

    [Fact]
    public void The_smiths_bust_leaves_the_anvil_out()
    {
        CompiledVectorRig smith = Rig(204);

        CompiledVectorRig bust = smith.Bust();

        bust.Shapes.Should().NotContain(s => s.Bone == VectorBoneId.Tail || s.Bone == VectorBoneId.Cape, "no anvil, no sparks");
        float wide = bust.SouthPortraitBounds.Z - bust.SouthPortraitBounds.X;
        float middle = (bust.SouthPortraitBounds.Z + bust.SouthPortraitBounds.X) / 2f;
        wide.Should().BeLessThan(smith.SouthPortraitBounds.Z - smith.SouthPortraitBounds.X);
        MathF.Abs(middle).Should().BeLessThan(4f, "the smith sits in the middle of the frame");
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
                    isNormalized: false, art: art, overlays: RigOverlay.AfterDark, overlayTime: frame / 60f);
            }

            lights.Clear();
            CreatureLights.Collect(lights, art, crowd, in view, frame / 60f, steady: false, afterDark: true, s_ground);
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

    // The longest stretch in which nothing but the breath moves: no bone goes sideways, turns or changes size.
    private static float LongestRestSeconds(CompiledVectorRig rig, float duration)
    {
        const float step = 0.05f;
        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
        Span<BonePose> last = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose("idle", "idle", 0f, isNormalized: false, last);
        float longest = 0f;
        float rest = 0f;
        for (float t = step; t < duration * 2f; t += step)
        {
            rig.EvaluatePose("idle", "idle", t % duration, isNormalized: false, pose);
            bool moved = false;
            for (int bone = 0; bone < pose.Length; bone++)
            {
                moved |= !(pose[bone] with { Dy = 0f }).Equals(last[bone] with { Dy = 0f });
            }

            rest = moved ? 0f : rest + step;
            longest = MathF.Max(longest, MathF.Min(rest, duration));
            pose.CopyTo(last);
        }

        return longest;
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

    // Where the guard's light falls for a guard standing at the origin.
    private static Vector2 LightOf(bool afterDark)
    {
        RemoteEntityView[] guard = [new(1, EntityKind.Npc, "guard", Vector2.Zero, default, 8f, 100f, 100f, Guard, default)];
        List<PointLight> lights = new(4);
        RectangleF view = new(-500f, -500f, 1000f, 1000f);
        CreatureLights.Collect(lights, HeroArt.Library, guard, in view, 0f, steady: true, afterDark, s_ground);
        return lights.Should().ContainSingle().Which.Position;
    }

    private static HeadlessGeometry Draw(CompiledVectorRig rig, Direction8 direction, string clip, float time, RigOverlay overlays = RigOverlay.None)
    {
        HeadlessGeometry geometry = new(ArtPixel);
        VectorRigRenderer.DrawEntityRig(
            geometry.Batch, rig, new Vector2(100f, 100f), direction, clip, time, isNormalized: false, art: HeroArt.Library, overlays: overlays, overlayTime: time);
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

    private static CompiledVectorRig Compile(string file) => RigCompiler.Compile(file, "t", 1, "#FFFFFF");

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
