// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The whole HUD under the ground is the HUD above it: the same frame, drawn with the mood and without.</summary>
[Collection("GameText")]
public sealed class UnderworldHudPlacesTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void Render_UnderTheGround_KeepsEveryPlaceAndValueTheHudHasAboveGround()
    {
        ILocalizer previous = GameText.Current;
        GameText.Current = EnglishText.Create();
        try
        {
            StillWorld world = new();
            using GL gl = FrameRecorder.Create();
            using GraphicsDevice device = new(gl);
            using SpriteBatch sprites = new(device);
            using HudOverlay hud = new(ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
            for (int frame = 0; frame < 120; frame++)
            {
                hud.Stepper.Update(world, Width, Height, 1f / 60f);
                hud.Painter.Render(world, sprites, Width, Height, 1f / 60f);
            }

            Dictionary<(float X, float Y, float U, float V), int> above = FrameRecorder.Corners(() => hud.Painter.Render(world, sprites, Width, Height, 0f));

            // The same world and the same moment: only the sense is told that the hero is below.
            IWorldTerrainView deep = Substitute.For<IWorldTerrainView>();
            deep.TryGetChunkWorld().Returns(new ChunkWorld2D(new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)), 32f));
            hud.Stepper.Underworld.Step(deep, 0.95f, 60f, new DisplaySettings());
            Dictionary<(float X, float Y, float U, float V), int> below = FrameRecorder.Corners(() => hud.Painter.Render(world, sprites, Width, Height, 0f));

            above.Should().HaveCountGreaterThan(500, "the frame is a filled HUD");

            // Two things are meant to differ: the clock tells no hour below, and the radar takes no wash of daylight.
            RectangleF clock = RightColumnLayout.GetClockRect(Width, showMinimap: true);
            clock = clock with { Height = clock.Height + RightColumnLayout.ClockNightLineHeight };
            RectangleF map = RightColumnLayout.GetMinimapMapRect(Width);
            (float X, float Y, float U, float V)[] lost =
            [
                .. above.Keys.Where(p => below.GetValueOrDefault(p) < above[p]
                    && !(p.X >= clock.X && p.X <= clock.Right && p.Y >= clock.Y && p.Y <= clock.Bottom)
                    && !IsOfTheWash(new Vector2(p.X, p.Y), in map)),
            ];
            lost.Should().BeEmpty("every plate, bar, slot, mark and word stays where it is and says what it said");
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    // The wash is a filled disc over the radar: its middle and the corners on its rim.
    private static bool IsOfTheWash(Vector2 at, in RectangleF map)
    {
        float away = Vector2.Distance(at, map.Center);
        return away < 0.5f || MathF.Abs(away - (map.Width * 0.5f)) < 0.5f;
    }
}
