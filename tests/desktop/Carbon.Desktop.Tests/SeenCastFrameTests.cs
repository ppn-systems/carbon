// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Composition;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Overlays;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.VectorArt;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>Other anglers in a whole world frame (ADR-153 D11, D12).</summary>
[Collection("GameText")]
public sealed class SeenCastFrameTests(ITestOutputHelper output) : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;
    private const float Tile = 32f;
    private const int Frames = 30;

    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void AnAnglerOutsideTheView_IsDrawnWhileTheFloatIsInIt()
    {
        Vector2 hero = new StillWorld().LocalPlayerInterpolatedPosition;
        Vector2 far = hero + new Vector2(2000f, 0f);

        long unseen = Vertices(far, hero + new Vector2(1900f, 0f));
        long seen = Vertices(far, hero + new Vector2(96f, 0f));

        seen.Should().BeGreaterThan(unseen, "the float and its line are in the view");
        unseen.Should().Be(Vertices(far, water: null), "neither the angler nor the float is in the view");
    }

    [Theory]
    [InlineData(GraphicsQuality.Low, false)]
    [InlineData(GraphicsQuality.High, false)]
    [InlineData(GraphicsQuality.High, true)]
    public void EightAnglers_AllocateNothingInAFrame(GraphicsQuality quality, bool reduced)
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        SeenCast[] casts = [SeenCast.Thrown, SeenCast.Lying, SeenCast.Landed, SeenCast.GotAway, SeenCast.Empty, SeenCast.CalledOff, SeenCast.Lying, SeenCast.Landed];
        for (int i = 0; i < casts.Length; i++)
        {
            Vector2 at = world.LocalPlayerInterpolatedPosition + new Vector2((i - 4) * 48f, 64f);
            // Each at its own age, so that the frames hold every picture of a cast.
            world.Entities.Add(Angler(world, 900UL + (ulong)i, at, at + new Vector2(0f, 96f), casts[i], age: casts[i] == SeenCast.Landed && i == 7 ? 1.5f : 0.3f));
        }

        using Scene scene = new(world, quality, reduced);
        scene.Render(240);
        long draws = scene.Device.DrawCallCount;
        AllocationWindow window = AllocationProbe.Start();
        scene.Render(Frames);
        AllocationResult result = window.Stop(Frames);

        output.WriteLine($"{quality}: bytes per frame {result.BytesPerIteration}, draws per frame {(scene.Device.DrawCallCount - draws) / (double)Frames}");
        result.Bytes.Should().Be(0L, result.ToString());
        // Seven: what stands on a chunk takes a draw of its own, after the ground of all chunks.
        ((scene.Device.DrawCallCount - draws) / Frames).Should().BeLessThanOrEqualTo(7L);
    }

    [Fact]
    public void ThePlate_StaysOverAHeldFish_AlsoInAJump_AndOnlyWithTheRodInHand()
    {
        StillWorld world = new();
        IVectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;
        Vector2 at = world.LocalPlayerInterpolatedPosition + new Vector2(64f, 64f);
        RemoteEntityView holding = Angler(world, 900UL, at, at + new Vector2(0f, 96f), SeenCast.Landed, age: 2f);
        RemoteEntityView jumping = holding with { JumpHeight = 12f };
        RemoteEntityView emptyHanded = holding with { EquippedWeaponId = 0 };

        float standing = FigureCrown.AboveCatch(world.Figures(), art, in holding, reduceMotion: false);

        standing.Should().BeLessThan(holding.Position.Y);
        FigureCrown.AboveCatch(world.Figures(), art, in jumping, reduceMotion: false).Should().BeApproximately(standing - 12f, 1e-3f);
        FigureCrown.AboveCatch(world.Figures(), art, in emptyHanded, reduceMotion: false).Should().Be(float.PositiveInfinity, "no fish shows without the rod");
    }

    private static long Vertices(Vector2 angler, Vector2? water)
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        world.Entities.Add(Angler(world, 900UL, angler, water ?? angler, water is null ? SeenCast.None : SeenCast.Lying, age: 1f));
        using Scene scene = new(world, GraphicsQuality.High, reduced: true);
        scene.Render(60);
        long before = scene.Device.VertexCount;
        scene.Render(1);
        return scene.Device.VertexCount - before;
    }

    private static RemoteEntityView Angler(StillWorld world, ulong id, Vector2 at, Vector2 water, SeenCast cast, float age)
    {
        ushort rod = (ushort)world.Items.Rules.ItemCatalog.ResolveId("wood_rod");
        ushort fish = (ushort)world.Items.Rules.ItemCatalog.ResolveId("minnow");
        RemoteEntityView player = world.Entities.First(e => e.Kind == EntityKind.Player);
        return player with
        {
            NetworkId = id,
            Position = at,
            Velocity = Vector2.Zero,
            CurrentHealth = player.MaxHealth,
            EquippedWeaponId = rod,
            Cast = new RemoteCast(cast, (int)MathF.Floor(water.X / Tile), (int)MathF.Floor(water.Y / Tile), fish, age),
        };
    }

    // One renderer and what it draws with, held for a run of frames.
    private sealed class Scene : IDisposable
    {
        private readonly StillWorld _world;
        private readonly GL _gl = HeadlessGl.Create();
        private readonly WorldSceneRenderer _renderer;
        private readonly SpriteBatch _sprites;
        private readonly HudOverlayRenderer _hud;
        private readonly CameraRig2D _camera = new(new Camera2D(Width, Height), macroView: false);

        public Scene(StillWorld world, GraphicsQuality quality, bool reduced)
        {
            _world = world;
            this.Device = new GraphicsDevice(_gl);
            DesktopOptions options = new(TestMachine.Paths(), TestMachine.Resources);
            _renderer = new WorldSceneRenderer(this.Device, options.View, TestMachine.Resources, VectorArtLibrary.LoadOrDefault(TestMachine.Resources))
            {
                QualityChoice = quality,
                Feel = new ImpactFeelOptions(ReduceFlashes: reduced, ReduceMotion: reduced),
            };
            _sprites = new SpriteBatch(this.Device);
            _hud = new HudOverlayRenderer(ShownWorldSession.Over(world), this.Device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
            _hud.Stepper.Update(world, Width, Height, Step);
            _camera.Camera.Position = world.LocalPlayerInterpolatedPosition;
        }

        public GraphicsDevice Device { get; }

        public void Render(int frames)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                _renderer.Render(
                    _world, _camera, new FrameStep(Width, Height, Step, 1f), _sprites,
                    new AimInput(_world.LocalPlayerInterpolatedPosition), new OverlayText(_hud.Fonts, _hud.NumberFonts));
            }
        }

        public void Dispose()
        {
            _hud.Dispose();
            _sprites.Dispose();
            _renderer.Dispose();
            this.Device.Dispose();
            _gl.Dispose();
        }
    }
}
