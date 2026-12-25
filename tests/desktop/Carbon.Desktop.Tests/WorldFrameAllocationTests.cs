// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Testing;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.OpenGL.Device;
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

    private void Measure(GraphicsQuality quality, bool arenas, long drawCeiling)
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using WorldSceneRenderer renderer = new(device, new DesktopOptions(), VectorArtLibrary.LoadOrDefault()) { QualityChoice = quality };
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(device, string.Empty, VectorArtLibrary.LoadOrDefault(), uiSettings: new UiSettings());
        hud.Update(world, Width, Height, Step);
        CameraRig2D camera = new(new Camera2D(Width, Height), macroView: false);
        camera.Camera.Position = world.LocalPlayerInterpolatedPosition;

        for (int frame = 0; frame < 240; frame++)
        {
            if (frame == 235)
            {
                world.Strike();
            }

            renderer.Render(
                world, camera, Width, Height, Step, 1f, sprites, hud.Font,
                world.LocalPlayerInterpolatedPosition, showCombatNumbers: true, fontSet: hud.WorldFontSet);
        }

        if (arenas)
        {
            // A duel at its busiest and a war's three flags stand on the ground of the measured frames.
            Vector2 here = world.LocalPlayerInterpolatedPosition;
            renderer.DuelRing.Show(new DuelRingSight(here, 384f, 32f, 1f, here + new Vector2(384f, 0f), here));
            renderer.WarFlags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Neutral);
            renderer.Render(
                world, camera, Width, Height, Step, 1f, sprites, hud.Font,
                world.LocalPlayerInterpolatedPosition, showCombatNumbers: true, fontSet: hud.WorldFontSet);
            _ = renderer.DuelRing.IsShown.Should().BeTrue();
        }

        long draws = device.DrawCallCount;
        long vertices = device.VertexCount;
        AllocationWindow window = AllocationProbe.Start();
        for (int frame = 0; frame < Frames; frame++)
        {
            renderer.Render(
                world, camera, Width, Height, Step, 1f, sprites, hud.Font,
                world.LocalPlayerInterpolatedPosition, showCombatNumbers: true, fontSet: hud.WorldFontSet);
        }

        AllocationResult result = window.Stop(Frames);
        output.WriteLine($"{quality}: bytes per frame {result.BytesPerIteration}, draws per frame {(device.DrawCallCount - draws) / (double)Frames}, vertices per frame {(device.VertexCount - vertices) / Frames}");
        _ = result.Bytes.Should().Be(0L, result.ToString());
        _ = ((device.DrawCallCount - draws) / Frames).Should().BeLessThanOrEqualTo(drawCeiling);
    }
}
