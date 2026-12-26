// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>A whole world frame of a still world allocates nothing, and its draw calls stay under their ceiling.</summary>
[Collection("GameText")]
public sealed class WorldFrameAllocationTests(ITestOutputHelper output) : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;
    private const int Frames = 30;
    private const long DrawCeiling = 6L;

    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData(GraphicsQuality.Low)]
    [InlineData(GraphicsQuality.Medium)]
    [InlineData(GraphicsQuality.High)]
    public void Render_StillWorldAfterWarmUp_StaysInItsBudget(GraphicsQuality quality) => this.Measure(quality, arenas: false, DrawCeiling);

    // The ring and the flags may fill the world's vertex buffer once more (prompt 257: at most one draw call more).
    [Theory]
    [InlineData(GraphicsQuality.Low)]
    [InlineData(GraphicsQuality.Medium)]
    [InlineData(GraphicsQuality.High)]
    public void Render_WithADuelRingAndWarFlags_AllocatesNothingAndAddsAtMostOneDraw(GraphicsQuality quality) =>
        this.Measure(quality, arenas: true, DrawCeiling + 1L);

    // Prompt 304: what the weather leaves is drawn under each sky it can leave behind, still allocating nothing.
    [Theory]
    [InlineData(GraphicsQuality.Low, "dry")]
    [InlineData(GraphicsQuality.High, "dry")]
    [InlineData(GraphicsQuality.Low, "after rain")]
    [InlineData(GraphicsQuality.High, "after rain")]
    [InlineData(GraphicsQuality.Low, "snow")]
    [InlineData(GraphicsQuality.High, "snow")]
    public void Render_UnderWhatTheWeatherLeft_StaysInItsBudget(GraphicsQuality quality, string sky)
    {
        // The tundra's own frame fills the buffer more often than the village's: the marks may fill it once more.
        long ceiling = sky == "snow"
            ? this.Measure(quality, arenas: false, long.MaxValue, "dry", snowLand: true).Draws + 1L
            : DrawCeiling;
        this.Measure(quality, arenas: false, ceiling, sky);
    }

    // D15: at 1920 x 1080 the marks add at most 1,200 quads to the frame of the same ground gone dry.
    [Theory]
    [InlineData("after rain")]
    [InlineData("snow")]
    public void The_marks_of_the_weather_stay_in_their_budget_and_allocate_nothing(string sky)
    {
        bool snow = sky == "snow";
        (long dryVertices, long dryDraws) = this.Measure(
            GraphicsQuality.High, arenas: false, long.MaxValue, "dry", 1920, 1080, snowLand: snow);
        (long vertices, _) = this.Measure(GraphicsQuality.High, arenas: false, dryDraws + 1L, sky, 1920, 1080, snowLand: snow);

        _ = (vertices - dryVertices).Should().BeInRange(1L, 7200L);
    }

    private (long Vertices, long Draws) Measure(
        GraphicsQuality quality, bool arenas, long drawCeiling, string sky = "rain", int width = Width, int height = Height,
        bool? snowLand = null)
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = snowLand ?? (sky == "snow") ? InTheSnow() : new StillWorld();
        WeatherPast? past = null;
        if (sky != "rain")
        {
            // Under a clear noon sky the rain field is gone, so only what was left differs between these skies.
            world.Weather = WeatherKind.Clear;
            world.RainIntensity = 0f;
            world.TimeHour = 12f;
            past = sky switch { "after rain" => new WeatherPast(200f, 20f), "snow" => new WeatherPast(240f, 0f), _ => null };
        }

        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using WorldSceneRenderer renderer = new(device, new ViewOptions { WeatherPast = past }, VectorArtLibrary.LoadOrDefault())
        {
            QualityChoice = quality,
        };
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(device, string.Empty, VectorArtLibrary.LoadOrDefault());
        hud.Stepper.Update(world, width, height, Step);
        CameraRig2D camera = new(new Camera2D(width, height), macroView: false);
        camera.Camera.Position = world.LocalPlayerInterpolatedPosition;

        for (int frame = 0; frame < 240; frame++)
        {
            if (frame == 235)
            {
                world.Strike();
            }

            renderer.Render(
                world, camera, new FrameStep(width, height, Step, 1f), sprites,
                new AimInput(world.LocalPlayerInterpolatedPosition), new OverlayText(hud.Fonts, hud.NumberFonts));
        }

        if (arenas)
        {
            // A duel at its busiest and a war's three flags stand on the ground of the measured frames.
            Vector2 here = world.LocalPlayerInterpolatedPosition;
            renderer.DuelRing.Show(new DuelRingSight(here, 384f, 32f, 1f, here + new Vector2(384f, 0f), here));
            renderer.WarFlags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Neutral);
            renderer.Render(
                world, camera, new FrameStep(width, height, Step, 1f), sprites,
                new AimInput(world.LocalPlayerInterpolatedPosition), new OverlayText(hud.Fonts, hud.NumberFonts));
            _ = renderer.DuelRing.IsShown.Should().BeTrue();
        }

        long draws = device.DrawCallCount;
        long vertices = device.VertexCount;
        AllocationWindow window = AllocationProbe.Start();
        for (int frame = 0; frame < Frames; frame++)
        {
            renderer.Render(
                world, camera, new FrameStep(width, height, Step, 1f), sprites,
                new AimInput(world.LocalPlayerInterpolatedPosition), new OverlayText(hud.Fonts, hud.NumberFonts));
        }

        AllocationResult result = window.Stop(Frames);
        output.WriteLine($"{quality}: bytes per frame {result.BytesPerIteration}, draws per frame {(device.DrawCallCount - draws) / (double)Frames}, vertices per frame {(device.VertexCount - vertices) / Frames}");
        _ = result.Bytes.Should().Be(0L, result.ToString());
        _ = ((device.DrawCallCount - draws) / Frames).Should().BeLessThanOrEqualTo(drawCeiling);
        return ((device.VertexCount - vertices) / Frames, (device.DrawCallCount - draws) / Frames);
    }

    // A still world whose hero and house stand in the tundra.
    private static StillWorld InTheSnow()
    {
        ChunkWorld2D land = new(new ProceduralWorldGenerator(1337UL), 32f);
        for (int ring = 0; ring < 200; ring++)
        {
            int tx = -ring * 16;
            for (int ty = -ring * 16; ty <= ring * 16; ty += 16)
            {
                land.UpdateAroundPosition(new Vector2(tx * 32f, ty * 32f), chunkRadius: 1, evictionRadius: 2);
                if (SnowLand.Is(land.PeekTileAtWorld(tx, ty).Biome) && SnowLand.Is(land.PeekTileAtWorld(tx + 8, ty + 8).Biome))
                {
                    return new StillWorld(tx, ty);
                }
            }
        }

        throw new InvalidOperationException("seed 1337 has no tundra near its start");
    }
}
