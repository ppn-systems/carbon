// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.Effects.Skills;
using Carbon.App.Rendering.World.Shots;
using Carbon.App.Rendering.World.Shots.Shapes;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Shots in flight and their ends (docs/art/combat-animation.md, ADR-164).</summary>
public sealed class ShotTests
{
    private const float ArtPixel = 1.5f;

    private static readonly ViewBounds s_view = new(0f, 0f, 640f, 360f);

    private static readonly Vector2[] s_aims =
    [
        new(1f, 0f), new(1f, 1f), new(0f, 1f), new(-1f, 1f), new(-1f, 0f), new(-1f, -1f), new(0f, -1f), new(1f, -1f),
    ];

    [Fact]
    public void Every_shipped_shot_has_a_row_and_every_row_a_shooter()
    {
        HashSet<ushort> shot = [.. Shipped("monsters.json", "projectileVisual"), .. Shipped("skills.json", "projectileVisual"), .. Shipped("items.json", "projectileArchetype")];

        shot.Should().OnlyContain(number => ShotTable.Has(number), "what ships has a picture of its own");
        ShotTable.Rows.ToArray().Select(static row => row.Number).Should().OnlyContain(number => shot.Contains(number), "a row nothing shoots is dead");
    }

    [Fact]
    public void No_monster_shoots_with_a_heros_number() =>
        Shipped("monsters.json", "projectileVisual").Should().OnlyContain(number => ShotSide.IsMonsters(number));

    [Fact]
    public void The_trapper_shoots_a_bolt_and_the_scorpion_venom()
    {
        static ShotForm[] Forms(string monster) => [.. ShotsOf(monster).Select(static number => ShotTable.Of(number).Form).Distinct()];

        Forms("gnoll_trapper").Should().Equal(ShotForm.Bolt);
        Forms("dune_scorpion").Should().Equal(ShotForm.Venom);
    }

    [Fact]
    public void Every_form_differs_in_one_ink()
    {
        ushort[] forms = [10, 11, 12, 14, 17, 19];
        forms.Select(static number => ShotTable.Of(number).Form).Distinct().Should().HaveCount(Enum.GetValues<ShotForm>().Length);

        foreach (bool hostile in (bool[])[false, true])
        {
            foreach (Vector2 aim in s_aims)
            {
                for (int i = 0; i < forms.Length; i++)
                {
                    for (int j = i + 1; j < forms.Length; j++)
                    {
                        HashSet<(int X, int Y)> one = Silhouette(forms[i], aim, hostile);
                        one.SymmetricExceptWith(Silhouette(forms[j], aim, hostile));

                        one.Count.Should().BeGreaterThan(12, $"{forms[i]} and {forms[j]} flying {aim}, hostile {hostile}, are two shapes");
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_arrow_has_its_head_ahead_and_its_feathers_behind_all_eight_ways(bool ofBone)
    {
        ShotSprite arrow = new(ofBone ? ShotArtwork.BoneArrow : ShotArtwork.Arrow, hostile: ofBone, heavy: false);

        for (int way = 0; way < ShotSprite.Ways; way++)
        {
            (int x, int y) = ShotSprite.Step(way);
            Vector2 ahead = Vector2.Normalize(new Vector2(x, y));
            ShotInk[] head = ofBone ? [ShotInk.Bone] : [ShotInk.Head, ShotInk.Glint];

            float point = Along(arrow.Cells(way), ahead, head);
            float feathers = Along(arrow.Cells(way), ahead, [ShotInk.Fletch]);

            (point - feathers).Should().BeGreaterThan(5f, $"way {way}");
        }
    }

    // Where the pixels of the given inks lie on the whole, measured along a direction.
    private static float Along(ReadOnlySpan<ShotCell> cells, Vector2 direction, ShotInk[] inks)
    {
        float sum = 0f;
        int count = 0;
        foreach (ShotCell cell in cells)
        {
            if (inks.Contains(cell.Ink))
            {
                int pixels = cell.Width * cell.Height;
                sum += Vector2.Dot(new Vector2(cell.X + ((cell.Width - 1) * 0.5f), cell.Y + ((cell.Height - 1) * 0.5f)), direction) * pixels;
                count += pixels;
            }
        }

        count.Should().BeGreaterThan(0, $"the arrow has {string.Join(" or ", inks)}");
        return sum / count;
    }

    [Fact]
    public void A_monsters_shot_differs_from_a_heros_in_one_ink()
    {
        foreach (Vector2 aim in s_aims)
        {
            // The bone arrow of a skeleton against the wooden arrow of a hero.
            HashSet<(int X, int Y)> hero = Silhouette(1, aim, hostile: false);
            HashSet<(int X, int Y)> monster = Silhouette(10, aim, hostile: true);

            monster.Except(hero).Should().NotBeEmpty("the leading edge stands outside the outline, flying {0}", aim);
            hero.Except(monster).Should().NotBeEmpty("a monster's tail is broken, flying {0}", aim);
        }
    }

    [Theory]
    [InlineData(20, 15)]
    [InlineData(21, 17)]
    [InlineData(22, 11)]
    [InlineData(23, 17)]
    [InlineData(24, 12)]
    public void A_heavy_shot_is_larger_than_a_normal_one(int heavy, int normal) =>
        Silhouette((ushort)heavy, Vector2.UnitX, hostile: true).Count.Should().BeGreaterThan(Silhouette((ushort)normal, Vector2.UnitX, hostile: true).Count * 5 / 4);

    [Fact]
    public void A_shot_that_is_gone_bursts_where_it_was_last_seen()
    {
        ShotStage stage = new();
        IWorldTerrainView world = World(Shot(7UL, 10, new Vector2(200f, 100f)));
        stage.Advance(world, in s_view, 0.016f);

        world.RemoteEntities.Returns([]);
        stage.Advance(world, in s_view, 0.016f);

        stage.Bursting.Should().Be(1);
        using HeadlessGeometry geometry = new(ArtPixel);
        stage.Draw(geometry.Batch, [], default);
        Vector2 middle = Middle(geometry);
        Vector2.Distance(middle, new Vector2(200f, 100f) + ShotPainter.Height).Should().BeLessThan(8f);

        stage.Advance(world, in s_view, ShotBurstPainter.Seconds);
        stage.Bursting.Should().Be(0, "a burst is short");
    }

    [Fact]
    public void A_new_world_forgets_the_shots()
    {
        ShotStage stage = new();
        IWorldTerrainView world = World(Shot(7UL, 10, new Vector2(200f, 100f)));
        stage.Advance(world, in s_view, 0.016f);

        ((IFigureForgetting)world).TimesForgotten.Returns(1);
        world.RemoteEntities.Returns([]);
        stage.Advance(world, in s_view, 0.016f);

        stage.Bursting.Should().Be(0);
    }

    [Fact]
    public void A_shot_off_the_screen_does_not_burst()
    {
        ShotStage stage = new();
        IWorldTerrainView world = World(Shot(7UL, 10, new Vector2(900f, 100f)));
        stage.Advance(world, in s_view, 0.016f);

        world.RemoteEntities.Returns([]);
        stage.Advance(world, in s_view, 0.016f);

        stage.Bursting.Should().Be(0);
    }

    [Fact]
    public void Quiet_settings_take_the_pulse_and_the_light_from_a_shot()
    {
        ShotKind orb = ShotTable.Of(14);
        ShotSettings full = default;
        ShotSettings calm = new(Low: false, ReduceFlashes: true, ReduceMotion: false);
        ShotSettings still = new(Low: false, ReduceFlashes: false, ReduceMotion: true);
        ShotSettings low = new(Low: true, ReduceFlashes: false, ReduceMotion: false);
        float second = ShotPose.Seconds * 1.5f;

        ShotPose.Second(orb, second, in full).Should().BeTrue();
        ShotPose.Second(orb, second, in calm).Should().BeFalse();
        ShotPose.Second(orb, second, in still).Should().BeFalse();
        ShotGlow.TryOf(orb, hostile: false, Vector2.Zero, in full, out _).Should().BeTrue();
        ShotGlow.TryOf(orb, hostile: false, Vector2.Zero, in calm, out _).Should().BeFalse();
        ShotGlow.TryOf(orb, hostile: false, Vector2.Zero, in low, out _).Should().BeFalse();
        ShotBurstColours(orb, in full).Should().Contain(ElementInks.Of(Element.Dark).Core);
        ShotBurstColours(orb, in calm).Should().NotContain(ElementInks.Of(Element.Dark).Core, "no white peak under Reduce Flashes");
    }

    [Fact]
    public void Reduce_Flashes_holds_a_fire_orb()
    {
        ShotSettings calm = new(Low: false, ReduceFlashes: true, ReduceMotion: false);

        ShotPose.Second(ShotTable.Of(15), ShotPose.Seconds * 1.5f, default).Should().BeTrue();
        ShotPose.Second(ShotTable.Of(15), ShotPose.Seconds * 1.5f, in calm).Should().BeFalse();
    }

    [Fact]
    public void A_plain_shot_of_a_monster_glows_faintly_and_a_heros_does_not()
    {
        ShotSettings calm = new(Low: false, ReduceFlashes: true, ReduceMotion: false);
        ShotSettings low = new(Low: true, ReduceFlashes: false, ReduceMotion: false);

        foreach (ushort number in (ushort[])[10, 11, 13])
        {
            ShotGlow.TryOf(ShotTable.Of(number), hostile: true, Vector2.Zero, default, out PointLight light).Should().BeTrue();
            (light.Radius, light.Intensity).Should().Be((32f, 0.45f));
            ShotGlow.TryOf(ShotTable.Of(number), hostile: true, Vector2.Zero, in calm, out _).Should().BeFalse();
            ShotGlow.TryOf(ShotTable.Of(number), hostile: true, Vector2.Zero, in low, out _).Should().BeFalse();
        }

        ShotGlow.TryOf(ShotTable.Of(1), hostile: false, Vector2.Zero, default, out _).Should().BeFalse();
    }

    [Fact]
    public void Low_has_the_short_tail_with_pixel_art_on()
    {
        ShotSettings low = new(Low: true, ReduceFlashes: false, ReduceMotion: false);

        Leftmost(in low).Should().BeGreaterThan(Leftmost(default), "half the tail trails a shot flying east");

        static int Leftmost(in ShotSettings settings)
        {
            PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
            PixelSurface surface = new(record, ArtPixel);
            ShotPainter.Paint(ref surface, new Vector2(300f, 300f), Vector2.UnitX, ShotTable.Of(1), second: false, hostile: false, in settings);
            return record[..surface.Quads].Min(static quad => quad.X);
        }
    }

    [Fact]
    public void Shots_and_bursts_stay_in_their_quads()
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        List<string> over = [];
        foreach (ShotKind kind in ShotTable.Rows.ToArray())
        {
            int allowed = kind.Size == ShotSize.Heavy ? 60 : 40;
            foreach (Vector2 aim in s_aims)
            {
                foreach ((bool second, bool hostile) in ((bool, bool)[])[(false, false), (true, false), (false, true), (true, true)])
                {
                    PixelSurface surface = new(record, ArtPixel);
                    ShotPainter.Paint(ref surface, new Vector2(300f, 300f), aim, kind, second, hostile, default);
                    if (surface.Asked > allowed)
                    {
                        over.Add($"{kind.Number} {aim} hostile {hostile} {surface.Asked}");
                    }
                }

                for (float age = 0f; age < ShotBurstPainter.Seconds; age += 0.02f)
                {
                    PixelSurface surface = new(record, ArtPixel);
                    ShotBurstPainter.Paint(ref surface, kind, new Vector2(300f, 300f), aim, age, default);
                    surface.Asked.Should().BeInRange(1, 40, $"burst of {kind.Number} flying {aim} at {age}");
                }
            }
        }

        over.Should().BeEmpty();
    }

    [Fact]
    public void Shots_and_bursts_allocate_nothing_in_a_frame()
    {
        ShotStage stage = new();
        RemoteEntityView[] flying = [Shot(1UL, 15, new Vector2(100f, 100f)), Shot(2UL, 17, new Vector2(200f, 100f))];
        FlyingWorld world = new(flying);
        using HeadlessGeometry geometry = new(ArtPixel);
        List<PointLight> lights = new(64);

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, frame =>
        {
            world.Count = frame % 30 < 15 ? 2 : 0;
            stage.Advance(world, in s_view, 0.016f);
            for (int i = 0; i < world.Count; i++)
            {
                ProjectileRenderer.Draw(geometry.Batch, in flying[i], lights, frame * 0.016f, default);
            }

            stage.Draw(geometry.Batch, lights, default);
            lights.Clear();
            geometry.Clear();
        });

        window.Bytes.Should().Be(0, $"shots are painted every frame ({window})");
    }

    private static HashSet<(int X, int Y)> Silhouette(ushort number, Vector2 aim, bool hostile)
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, ArtPixel);
        ShotPainter.Paint(ref surface, new Vector2(300f, 300f), aim, ShotTable.Of(number), second: false, hostile, default);
        HashSet<(int X, int Y)> cells = [];
        foreach (PixelQuad quad in record[..surface.Quads])
        {
            for (int y = quad.Y; y < quad.Y + quad.Height; y++)
            {
                for (int x = quad.X; x < quad.X + quad.Width; x++)
                {
                    _ = cells.Add((x, y));
                }
            }
        }

        return cells;
    }

    private static IEnumerable<Carbon.Graphics.Batching.Common.ColorRgba> ShotBurstColours(ShotKind kind, in ShotSettings settings)
    {
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        PixelSurface surface = new(record, ArtPixel);
        ShotBurstPainter.Paint(ref surface, kind, Vector2.Zero, Vector2.UnitX, 0f, in settings);
        return [.. record[..surface.Quads].Select(static quad => quad.Colour)];
    }

    private static Vector2 Middle(HeadlessGeometry geometry)
    {
        Vector2 least = new(float.MaxValue);
        Vector2 most = new(float.MinValue);
        foreach (Carbon.Graphics.Batching.Vertices.VertexColor vertex in geometry.Vertices)
        {
            least = Vector2.Min(least, vertex.Position);
            most = Vector2.Max(most, vertex.Position);
        }

        return (least + most) / 2f;
    }

    private static RemoteEntityView Shot(ulong id, ushort number, Vector2 at) =>
        new(id, EntityKind.Projectile, "shot", at, new Vector2(300f, 0f), 4f, 1f, 1f, ArchetypeId: number);

    private static IWorldTerrainView World(params RemoteEntityView[] shots)
    {
        IWorldTerrainView world = Substitute.For<IWorldTerrainView, IFigureForgetting>();
        world.RemoteEntities.Returns(shots);
        return world;
    }

    private static IEnumerable<ushort> Shipped(string file, string key)
    {
        using JsonDocument document = JsonDocument.Parse(Config(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        List<ushort> numbers = [];
        Collect(document.RootElement, key, numbers);
        return numbers;
    }

    private static List<ushort> ShotsOf(string monster)
    {
        using JsonDocument document = JsonDocument.Parse(Config("monsters.json"), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        List<ushort> numbers = [];
        Collect(document.RootElement.GetProperty("monsters").EnumerateArray().Single(m => m.GetProperty("id").GetString() == monster), "projectileVisual", numbers);
        return numbers;
    }

    private static string Config(string file) =>
        File.ReadAllText(Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "config", file));

    private static void Collect(JsonElement element, string key, List<ushort> into)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name == key && property.Value.ValueKind == JsonValueKind.Number)
                {
                    into.Add(property.Value.GetUInt16());
                }
                else
                {
                    Collect(property.Value, key, into);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                Collect(item, key, into);
            }
        }
    }

    // A world that holds nothing but shots, so that reading it allocates nothing.
    private sealed class FlyingWorld(RemoteEntityView[] shots) : IWorldTerrainView, IChunkChanges
    {
        public int Count { get; set; }

        public ChunkWorld2D ChunkWorld => null!;

        public WorldSimulation Simulation => null!;

        public Vector2 LocalPlayerInterpolatedPosition => default;

        public bool IsReady => true;

        public ulong WorldSeed => 0UL;

        public ISkyView Sky => null!;

        public App.Abstractions.World.Activities.IFishingSession Fishing => null!;

        public App.Abstractions.World.Exploration.IFarmingSession Farming => null!;

        public App.Abstractions.World.Activities.ITreasureSession Treasure => null!;

        public App.Abstractions.World.Combat.IDefenceSession Defence => null!;

        public App.Abstractions.World.Exploration.ILightningSession Lightning => null!;

        public App.Abstractions.World.Exploration.IChargeSession Charges => null!;

        public App.Abstractions.World.Activities.Runs.IWorldBossSession WorldBoss => null!;

        public IReadOnlyList<RemoteEntityView> RemoteEntities => this.Count == 0 ? [] : shots;

        public IChunkChanges ChunkChanges => this;

        public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination)
        {
        }
    }
}
