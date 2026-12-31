// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every HUD element class is drawn by one <see cref="HudComposition"/> list and every window class is registered once, and no
/// pass of one element runs another pass or another element (ADR-111 D1).
/// </summary>
public sealed class HudRegistrationTests : IDisposable
{
    private readonly HudOverlayRenderer _hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());

    public void Dispose() => _hud.Dispose();

    [Fact]
    public void EveryElementClassIsInOneDrawListOnce()
    {
        HudComposition composition = _hud.Elements.Composition;
        Type[] drawn =
        [
            .. composition.MainHud.Select(element => element.GetType()),
            .. composition.NightVeil.Select(element => element.GetType()),
            .. composition.DeathVeil.Select(element => element.GetType()),
            .. composition.DeathScreen.Select(element => element.GetType()),
            .. composition.ConnectionBanner.Select(element => element.GetType()),
            .. composition.ModAssetSyncBanner.Select(element => element.GetType()),
        ];

        // What stands in for the main HUD while the player looks on takes over some of its elements (ADR-202 D11).
        drawn = [.. drawn, .. composition.LookingOn.Select(element => element.GetType()).Except(drawn)];

        drawn.Should().BeEquivalentTo(Classes<HudElementView>(), "each element is drawn, and by one list only");
    }

    [Fact]
    public void EveryWindowClassIsRegisteredOnce() =>
        _hud.State.Windows.All.Select(window => window.GetType()).Should().BeEquivalentTo(Classes<HudWindow>());

    [Fact]
    public void ASecondRegistrationOfAWindowIsRefused()
    {
        Action again = () => new HudWindowRegistry().Register(_hud.ForgeWindow);

        again.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("skin")]
    [InlineData("geometry")]
    [InlineData("text")]
    public void APassRunsOnlyThatPassOfEachElementInListOrder(string pass)
    {
        List<(int Element, string Pass)> calls = [];
        HudElementView[] elements = [new RecordingElement(1, calls), new RecordingElement(2, calls), new RecordingElement(3, calls)];

        HudFrame frame = default;
        switch (pass)
        {
            case "skin":
                HudElementPasses.DrawSkins(elements, null!, in frame);
                break;
            case "geometry":
                HudElementPasses.DrawGeometries(elements, in frame);
                break;
            default:
                HudElementPasses.DrawTexts(elements, null!, in frame);
                break;
        }

        calls.Should().Equal((1, pass), (2, pass), (3, pass));
    }

    [Fact]
    public void LevelUpBanner_GeometryPass_DrawsNothingOfTheBountyTracker()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        HudFrame frame = default(HudFrame) with { World = world, ViewportWidth = 1280, ViewportHeight = 720 };

        _hud.Elements.Composition.MainHud.OfType<LevelUpBannerElement>().Single().DrawGeometry(in frame);

        world.ReceivedCalls().Should().BeEmpty("a hidden banner draws nothing, and the tracker's geometry is drawn by the tracker");
    }

    private static IEnumerable<Type> Classes<T>() =>
        typeof(T).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(T)) && !type.IsAbstract);

    private sealed class RecordingElement(int number, List<(int Element, string Pass)> calls) : HudElementView
    {
        internal override void DrawSkin(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in HudFrame frame) => calls.Add((number, "skin"));

        internal override void DrawGeometry(in HudFrame frame) => calls.Add((number, "geometry"));

        internal override void DrawText(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in HudFrame frame) => calls.Add((number, "text"));
    }
}
