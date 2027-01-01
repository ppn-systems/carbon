// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.World.Flight;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a frame of a flight costs the heap, with the real stage on a headless device.</summary>
public sealed class FlightFrameTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    [Theory]
    [InlineData(true, 12f, 0f, 0f)]
    [InlineData(false, 12f, 0f, 0f)]
    [InlineData(false, 23f, 1f, 0f)]
    [InlineData(true, 11f, 0f, 0.8f)]
    public void A_frame_of_a_flight_allocates_nothing(bool ascending, float hour, float night, float rain)
    {
        GraphicsDevice device = _device;
        using SpriteBatch sprites = new(device);
        using NineSliceUiSkin skin = NineSliceUiSkin.Load(device, TestMachine.Resources);
        using Texture2D texture = new(device.Gl, device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(texture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        using AirshipFlight flight = new();
        StillWorld world = new();
        FlightRequest request = new(
            device, VectorArtLibrary.LoadOrDefault(TestMachine.Resources), world.Figures(), sprites, skin, font, Matrix4x4.Identity, (1280, 720), (1280, 720))
        {
            Time = 1f,
            Hour = hour,
            Night = night,
            Rain = rain,
            Settings = new FlightSettings(ReduceMotion: false, ReduceFlashes: false, Low: false),
        };

        // The flight runs through its moving parts: the bank, the balloon, the sweep and the caption.
        void Frame(int i) => flight.Render(in request, FlightTimeline.Duration - (i % 43 * 0.05f), ascending);
        AllocationResult result = AllocationProbe.Measure(86, 86, Frame);

        result.Bytes.Should().Be(0L, result.ToString());
    }
}
