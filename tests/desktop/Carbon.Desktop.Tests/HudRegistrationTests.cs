// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every HUD element class is drawn by one <see cref="ElementOrder"/> list and every window class is registered once, and no
/// pass of one element runs another pass or another element (ADR-111 D1).
/// </summary>
public sealed class HudRegistrationTests : IDisposable
{
    private readonly HudOverlay _hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudState());

    public void Dispose() => _hud.Dispose();

    [Fact]
    public void EveryElementClassIsInOneDrawListOnce()
    {
        ElementOrder composition = _hud.Elements.Composition;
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

        drawn.Should().BeEquivalentTo(Classes<ElementView>(), "each element is drawn, and by one list only");
    }

    [Fact]
    public void EveryWindowClassIsRegisteredOnce() =>
        _hud.State.Windows.All.Select(window => window.GetType()).Should().BeEquivalentTo(Classes<InGameWindow>());

    [Fact]
    public void ASecondRegistrationOfAWindowIsRefused()
    {
        Action again = () => new WindowRegistry().Register(_hud.ForgeWindow);

        again.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("skin")]
    [InlineData("geometry")]
    [InlineData("text")]
    public void APassRunsOnlyThatPassOfEachElementInListOrder(string pass)
    {
        List<(int Element, string Pass)> calls = [];
        ElementView[] elements = [new RecordingElement(1, calls), new RecordingElement(2, calls), new RecordingElement(3, calls)];

        ElementFrame frame = default;
        switch (pass)
        {
            case "skin":
                ElementPasses.DrawSkins(elements, null!, in frame);
                break;
            case "geometry":
                ElementPasses.DrawGeometries(elements, in frame);
                break;
            default:
                ElementPasses.DrawTexts(elements, null!, in frame);
                break;
        }

        calls.Should().Equal((1, pass), (2, pass), (3, pass));
    }

    [Fact]
    public void LevelUpBanner_GeometryPass_DrawsNothingOfTheBountyTracker()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        ElementFrame frame = default(ElementFrame) with { ViewportWidth = 1280, ViewportHeight = 720 };

        new LevelUpBannerElement(_hud.Surface, world).DrawGeometry(in frame);

        world.ReceivedCalls().Should().BeEmpty("a hidden banner draws nothing, and the tracker's geometry is drawn by the tracker");
    }

    private static IEnumerable<Type> Classes<T>() =>
        typeof(T).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(T)) && !type.IsAbstract);

    private sealed class RecordingElement(int number, List<(int Element, string Pass)> calls) : ElementView
    {
        internal override void DrawSkin(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in ElementFrame frame) =>
            calls.Add((number, "skin"));

        internal override void DrawGeometry(in ElementFrame frame) => calls.Add((number, "geometry"));

        internal override void DrawText(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in ElementFrame frame) =>
            calls.Add((number, "text"));
    }
}
