// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Economy.Trading;
using Carbon.App.Hud.Composition;
using Carbon.App.VectorArt;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A whole HUD frame of a filled model, with no window and with a window open, allocates nothing and stays under its
/// ceiling of draw calls.
/// </summary>
[Collection("GameText")]
public sealed class HudFrameAllocationTests(ITestOutputHelper output) : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;
    private const int Frames = 30;

    public enum Window
    {
        None,
        Bag,
        Trader,
        PlayerTrade,
    }

    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData(Window.None, 3)]
    [InlineData(Window.Bag, 4)]
    [InlineData(Window.Trader, 4)]
    [InlineData(Window.PlayerTrade, 4)]
    [InlineData(Window.Trader, 4, "vi")]
    public void UpdateAndRender_FilledModelAfterWarmUp_StaysInItsBudget(Window window, int drawCeiling, string language = "en")
    {
        Localizer localizer = EnglishText.Create();
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;
        // With a ping, so the line beside the minimap is in the frame.
        StillWorld world = new() { Ping = new PingReading(PingState.Measured, 42, 44, 61, 0) };
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlay hud = new(ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        hud.Surface.Link = world;
        Open(hud, window);

        void Frame()
        {
            hud.Stepper.Update(world, Width, Height, Step);
            hud.Painter.Render(world, sprites, Width, Height, Step);
        }

        for (int frame = 0; frame < 240; frame++)
        {
            Frame();
        }

        // A countdown writes a new text when its second turns, so the quietest of three runs is what every frame costs.
        AllocationResult? quietest = null;
        long draws = 0L;
        for (int run = 0; run < 3; run++)
        {
            long drawsBefore = device.DrawCallCount;
            AllocationWindow measured = AllocationProbe.Start();
            for (int frame = 0; frame < Frames; frame++)
            {
                Frame();
            }

            quietest = AllocationProbe.Quieter(quietest, measured.Stop(Frames));
            draws = (device.DrawCallCount - drawsBefore) / Frames;
        }

        AllocationResult result = quietest!.Value;
        output.WriteLine($"{window}: bytes per frame {result.BytesPerIteration}, draws per frame {draws}");
        _ = result.Bytes.Should().Be(0L, result.ToString());
        _ = draws.Should().BeLessThanOrEqualTo(drawCeiling);
    }

    [Fact]
    public void UpdateAndRender_UnderTheGroundAfterWarmUp_AllocatesNothing()
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new(generator: new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlay hud = new(ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        hud.Surface.Link = world;
        // Deep enough that the edge, the creeping dark, the coal and the name of the land are all drawn.
        hud.State.Dread = 0.9f;

        void Frame()
        {
            hud.Stepper.Update(world, Width, Height, Step);
            hud.Painter.Render(world, sprites, Width, Height, Step);
        }

        for (int frame = 0; frame < 600; frame++)
        {
            Frame();
        }

        AllocationResult? quietest = null;
        for (int run = 0; run < 3; run++)
        {
            AllocationWindow measured = AllocationProbe.Start();
            for (int frame = 0; frame < Frames; frame++)
            {
                Frame();
            }

            quietest = AllocationProbe.Quieter(quietest, measured.Stop(Frames));
        }

        hud.Stepper.Underworld.Mood.Depth.Should().Be(1f);
        _ = quietest!.Value.Bytes.Should().Be(0L, quietest.Value.ToString());
    }

    private static void Open(HudOverlay hud, Window window)
    {
        switch (window)
        {
            case Window.Bag:
                hud.State.Windows.Open(hud.PlayerWindow);
                break;
            case Window.Trader:
                hud.TradeWindow.Show(new TraderView(
                    2UL, default, 1L, DateTimeOffset.UtcNow.AddHours(1),
                    [
                        new TraderOfferWire { ItemId = 2, UnitPrice = 10, Remaining = 5 },
                        new TraderOfferWire { ItemId = 3, UnitPrice = 20, Remaining = 4 },
                        new TraderOfferWire { ItemId = 4, UnitPrice = 30, Remaining = 3 },
                    ],
                    [new TraderPriceWire { ItemId = 2, UnitPrice = 1 }, new TraderPriceWire { ItemId = 3, UnitPrice = 2 }],
                    CanRepair: true));
                break;
            case Window.PlayerTrade:
                hud.PlayerTradeWindow.Show(new PlayerTradeView(
                    1U, PlayerTradePhase.Open, 1UL, "Ally", 1U, DateTimeOffset.UtcNow, false, false, false, false, 100L, 200L, [], []));
                break;
            case Window.None:
            default:
                break;
        }
    }
}
