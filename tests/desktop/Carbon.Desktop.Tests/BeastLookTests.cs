// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Beasts that look like themselves (prompt 381): faces that show, tails where a beast wears them.</summary>
public sealed class BeastLookTests
{
    // The words a shape may name its view with; the compiler reads any other word as "every view".
    private static readonly string[] s_views = ["any", "south", "side", "north", "notNorth", "notSide"];

    private static readonly Vector2 s_foot = new(150f, 150f);

    private static string ArtRoot =>
        VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found");

    [Fact]
    public void EveryShape_NamesAViewTheCompilerKnows()
    {
        List<string> unknown = [];
        foreach (string file in Directory.EnumerateFiles(ArtRoot, "*.cvg.json", SearchOption.AllDirectories))
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
            Collect(document.RootElement, Path.GetFileName(file), unknown);
        }

        unknown.Should().BeEmpty("a shape meant for one view must not be drawn from all of them");
    }

    [Theory]
    [InlineData("skeleton_archer", "eyeGlow")]
    [InlineData("sand_wyrm", "glow")]
    [InlineData("dust_djinn", "glow")]
    public void NothingCoversTheEyes_FromTheFront(string id, string eyeColour)
    {
        CompiledVectorRig rig = Monster(id);
        using HeadlessGeometry drawn = new(MountStage.ArtPixel);
        VectorRigRenderer.DrawEntityRig(drawn.Batch, rig, s_foot, Direction8.South, "idle", 0f, isNormalized: false);
        Dictionary<(int X, int Y), uint> painted = Painted(drawn);
        uint eye = Palette($"monsters/{id}.cvg.json", eyeColour);

        foreach (Vector2 marker in Eyes($"monsters/{id}.cvg.json"))
        {
            (int x, int y) = Cell(s_foot + (marker * (rig.WorldHeight / rig.DesignHeight)));
            Around(painted, x, y).Should().Contain(eye, $"the eye at {marker} is seen");
        }
    }

    [Theory]
    [InlineData("frost_wolf")]
    [InlineData("plains_stalker_hound")]
    [InlineData("thornback_boar")]
    public void ATailSeenFromBehind_HangsOnTheSpine(string id)
    {
        (float left, float right, _) = Extent(Monster(id), Direction8.North, VectorBoneId.Tail);

        float.Abs((left + right) / 2f).Should().BeLessThanOrEqualTo(0.75f, "a tail grows from the middle of the rump");
    }

    [Theory]
    [InlineData("frost_wolf")]
    [InlineData("plains_stalker_hound")]
    public void ATailSeenFromTheFront_StaysBehindTheHips(string id)
    {
        (_, _, float top) = Extent(Monster(id), Direction8.South, VectorBoneId.Tail);

        top.Should().BeGreaterThanOrEqualTo(-9f, "raised beside the chest, a tail reads as a waving paw");
    }

    [Fact]
    public void TheScorpionsSting_HooksOverToOneSide_FromTheFront()
    {
        using HeadlessGeometry drawn = Part(Monster("dune_scorpion"), Direction8.South, "idle", VectorBoneId.Tail);
        Dictionary<(int X, int Y), uint> tail = Painted(drawn);
        int top = tail.Keys.Min(static c => c.Y);
        int root = tail.Keys.Max(static c => c.Y);

        double sting = tail.Keys.Where(c => c.Y < top + 4).Average(static c => c.X);
        double stem = tail.Keys.Where(c => c.Y > root - 4).Average(static c => c.X);

        Math.Abs(sting - stem).Should().BeGreaterThan(1.5, "a straight stalk with a ball on it is not a sting");
    }

    [Fact]
    public void TheDjinnsHead_HasNoEars()
    {
        using HeadlessGeometry drawn = Part(Monster("dust_djinn"), Direction8.South, "idle", VectorBoneId.Head, VectorBoneId.Headgear);
        Dictionary<(int X, int Y), uint> head = Painted(drawn);
        int top = head.Keys.Min(static c => c.Y);

        foreach (int row in Enumerable.Range(top, 3))
        {
            int[] across = [.. head.Keys.Where(c => c.Y == row).Select(static c => c.X).Order()];
            across.Should().HaveCount(across[^1] - across[0] + 1, "a turban is one dome, with no points standing apart");
        }
    }

    [Fact]
    public void TheSandWyrm_CarriesNoLure()
    {
        CompiledVectorRig rig = Monster("sand_wyrm");
        using HeadlessGeometry drawn = new(MountStage.ArtPixel);
        VectorRigRenderer.DrawEntityRig(drawn.Batch, rig, s_foot, Direction8.South, "idle", 0f, isNormalized: false);
        uint glow = Palette("monsters/sand_wyrm.cvg.json", "glow");
        (int x, int y) = Cell(s_foot + (Eyes("monsters/sand_wyrm.cvg.json")[0] * (rig.WorldHeight / rig.DesignHeight)));

        IEnumerable<(int X, int Y)> lights = Painted(drawn).Where(p => p.Value == glow).Select(static p => p.Key);

        lights.Should().OnlyContain(c => Math.Abs(c.X - x) <= 3 && Math.Abs(c.Y - y) <= 3, "its eye is the only light it carries");
    }

    [Fact]
    public void TheHorsesMuzzle_IsDarkerThanItsCoat()
    {
        CompiledRideArt horse = MountStage.Mount(440U);
        using HeadlessGeometry drawn = Part(horse.Front, Direction8.South, "idle", VectorBoneId.Head);
        Dictionary<(int X, int Y), uint> head = Painted(drawn);
        int chin = head.Keys.Max(static c => c.Y);

        double muzzle = head.Where(c => c.Key.Y > chin - 4).Average(static c => Light(c.Value));

        muzzle.Should().BeLessThan(Light(Palette("mounts/brown_horse_front.cvg.json", "coat")), "a pale round snout is a pig's");
    }

    private static CompiledVectorRig Monster(string id) =>
        RigCompiler.Compile(Path.Combine(ArtRoot, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");

    // The given bones' own shapes, posed as the clip opens.
    private static HeadlessGeometry Part(CompiledVectorRig rig, Direction8 direction, string clipName, params VectorBoneId[] parts)
    {
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        _ = rig.TryGetAnimation(clipName, out CompiledVectorAnimation? clip);
        clip!.Sample(0f, isNormalized: false, bones);
        HeadlessGeometry geometry = new(MountStage.ArtPixel);
        float scale = rig.WorldHeight / rig.DesignHeight;
        ShapeColouring colouring = new(0f, 255);
        RigView view = direction == Direction8.North ? RigView.Back : RigView.Front;
        RigFigure figure = new(rig, bones, s_foot, new Vector2(scale, scale), view, in colouring);
        CompiledVectorShape[] own = [.. rig.Shapes.Where(s => parts.Contains(s.Bone))];
        RigPass.Draw(geometry.Batch, in figure, own);
        return geometry;
    }

    // In art pixels from the foot.
    private static (float Left, float Right, float Top) Extent(CompiledVectorRig rig, Direction8 direction, VectorBoneId bone)
    {
        using HeadlessGeometry drawn = Part(rig, direction, "idle", bone);
        Dictionary<(int X, int Y), uint> painted = Painted(drawn);
        painted.Should().NotBeEmpty($"the {bone} is drawn from the {direction}");
        return (painted.Keys.Min(static c => c.X), painted.Keys.Max(static c => c.X) + 1, painted.Keys.Min(static c => c.Y));
    }

    // The topmost solid colour of each art pixel, counted from the foot.
    private static Dictionary<(int X, int Y), uint> Painted(HeadlessGeometry geometry)
    {
        Dictionary<(int X, int Y), uint> pixels = [];
        ReadOnlySpan<ushort> indices = geometry.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            uint colour = geometry.Vertices[indices[i]].Color;
            if (colour >> 24 != 255U)
            {
                continue;
            }

            Vector2 a = ToArt(geometry.Vertices[indices[i]].Position);
            Vector2 b = ToArt(geometry.Vertices[indices[i + 1]].Position);
            Vector2 c = ToArt(geometry.Vertices[indices[i + 2]].Position);
            float area = Cross(b - a, c - a);
            if (float.Abs(area) < 0.001f)
            {
                continue;
            }

            Vector2 min = Vector2.Min(a, Vector2.Min(b, c));
            Vector2 max = Vector2.Max(a, Vector2.Max(b, c));
            for (int y = (int)float.Floor(min.Y); y <= (int)float.Floor(max.Y); y++)
            {
                for (int x = (int)float.Floor(min.X); x <= (int)float.Floor(max.X); x++)
                {
                    Vector2 p = new(x + 0.5f, y + 0.5f);
                    float u = Cross(b - a, p - a) / area;
                    float v = Cross(p - a, c - a) / area;
                    if (u >= 0f && v >= 0f && u + v <= 1f)
                    {
                        pixels[(x, y)] = colour;
                    }
                }
            }
        }

        return pixels;
    }

    private static Vector2 ToArt(Vector2 world) => (world - s_foot) / MountStage.ArtPixel;

    private static (int X, int Y) Cell(Vector2 world)
    {
        Vector2 art = ToArt(world);
        return ((int)float.Floor(art.X), (int)float.Floor(art.Y));
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    private static IEnumerable<uint> Around(Dictionary<(int X, int Y), uint> pixels, int x, int y) =>
        from dx in Enumerable.Range(-1, 3)
        from dy in Enumerable.Range(-1, 3)
        where pixels.ContainsKey((x + dx, y + dy))
        select pixels[(x + dx, y + dy)];

    private static uint Palette(string file, string key)
    {
        using JsonDocument rig = JsonDocument.Parse(File.ReadAllText(Path.Combine(ArtRoot, file)));
        string hex = rig.RootElement.GetProperty("palette").GetProperty(key).GetString()!;
        return new ColorRgba(
            Convert.ToByte(hex[1..3], 16), Convert.ToByte(hex[3..5], 16), Convert.ToByte(hex[5..7], 16)).PackedValue;
    }

    private static Vector2[] Eyes(string file)
    {
        using JsonDocument rig = JsonDocument.Parse(File.ReadAllText(Path.Combine(ArtRoot, file)));
        return
        [
            .. rig.RootElement.GetProperty("markers").GetProperty("eyes").EnumerateArray()
                .Select(static e => new Vector2(e.GetProperty("x").GetSingle(), e.GetProperty("y").GetSingle())),
        ];
    }

    private static double Light(uint packed) =>
        (0.299 * (packed & 0xFF)) + (0.587 * ((packed >> 8) & 0xFF)) + (0.114 * ((packed >> 16) & 0xFF));

    private static void Collect(JsonElement element, string file, List<string> unknown)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                Collect(item, file, unknown);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.NameEquals("facing") && property.Value.ValueKind == JsonValueKind.String &&
                    !s_views.Contains(property.Value.GetString(), StringComparer.OrdinalIgnoreCase))
                {
                    unknown.Add($"{file}: {property.Value.GetString()}");
                }

                Collect(property.Value, file, unknown);
            }
        }
    }
}
