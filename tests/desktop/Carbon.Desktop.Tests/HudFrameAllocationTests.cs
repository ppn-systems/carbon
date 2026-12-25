// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A whole HUD frame of a filled model, with no window and with a window open, allocates nothing and stays under its
/// ceiling of draw calls. A class that still allocates has its own named allowance, never a sum over the frame.
/// </summary>
[Collection("GameText")]
public sealed class HudFrameAllocationTests(ITestOutputHelper output) : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;
    private const int Frames = 30;

    // TradeModalWidget, which prompt 173 declares: GameText.Format of "trade.left" for each of the three listed rows
    // (3 x 40 B), and the closure and delegate of a basket card's total (88 B). Issue: the one the pull request names.
    private const long TradeModalWidgetBytes = 208L;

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
    [InlineData(Window.None, 3, 0L)]
    [InlineData(Window.Bag, 4, 0L)]
    [InlineData(Window.Trader, 4, TradeModalWidgetBytes)]
    [InlineData(Window.PlayerTrade, 4, 0L)]
    public void UpdateAndRender_FilledModelAfterWarmUp_StaysInItsBudget(Window window, int drawCeiling, long allowedBytes)
    {
        GameText.Current = EnglishText.Create();
        StillWorld world = new();
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(device, VectorArtLibrary.LoadOrDefault(), uiSettings: new UiSettings());
        Open(hud.State, window);

        void Frame()
        {
            hud.Update(world, Width, Height, Step);
            hud.Render(world, sprites, Width, Height, Step);
        }

        for (int frame = 0; frame < 240; frame++)
        {
            Frame();
        }

        // A countdown writes a new text when its second turns, so the quietest of three runs is what every frame costs.
        long bytes = long.MaxValue;
        long draws = 0L;
        for (int run = 0; run < 3; run++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long drawsBefore = device.DrawCallCount;
            for (int frame = 0; frame < Frames; frame++)
            {
                Frame();
            }

            draws = (device.DrawCallCount - drawsBefore) / Frames;
            bytes = Math.Min(bytes, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        output.WriteLine($"{window}: bytes per frame {bytes / (double)Frames}, draws per frame {draws}");
        _ = bytes.Should().Be(allowedBytes * Frames);
        _ = draws.Should().BeLessThanOrEqualTo(drawCeiling);
    }

    private static void Open(HudUiState state, Window window)
    {
        switch (window)
        {
            case Window.Bag:
                state.ShowPlayerModal = true;
                break;
            case Window.Trader:
                state.Trader = new TraderView(
                    2UL, default, 1L, DateTimeOffset.UtcNow.AddHours(1), [2, 3, 4], [10, 20, 30], [5, 5, 5], [5, 4, 3], [2, 3], [1, 2], CanRepair: true);
                break;
            case Window.PlayerTrade:
                state.PlayerTrade = new PlayerTradeView(
                    1U, PlayerTradePhase.Open, 1UL, "Ally", 1U, DateTimeOffset.UtcNow, false, false, false, false, 100L, 200L, [], []);
                break;
            case Window.None:
            default:
                break;
        }
    }
}
