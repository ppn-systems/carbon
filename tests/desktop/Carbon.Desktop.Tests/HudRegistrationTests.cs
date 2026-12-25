// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every HUD element and window is registered once, each pass walks <see cref="HudComposition"/> in order, and no pass of one
/// element runs another pass or another element (ADR-111 D1).
/// </summary>
public sealed class HudRegistrationTests : IDisposable
{
    private readonly HudOverlayRenderer _hud = new(
        Substitute.For<IGraphicsDevice>(), string.Empty,
        Substitute.For<IVectorArtLibrary>(),
        new HudUiState(),
        uiSettings: new UiSettings());

    public void Dispose() => _hud.Dispose();

    [Fact]
    public void EveryElementIsRegisteredWithAClassOfItsOwn()
    {
        HudElement[] all = Enum.GetValues<HudElement>();

        List<HudElementView> views = [.. all.Select(element => _hud.Elements[element])];

        views.Select(view => view.Element).Should().Equal(all);
        views.Select(view => view.GetType()).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryElementIsInADrawList()
    {
        List<HudElement> drawn =
        [
            .. HudComposition.MainHud,
            .. HudComposition.DeathVeil,
            .. HudComposition.DeathScreen,
            .. HudComposition.ConnectionBanner,
            .. HudComposition.ModAssetSyncBanner,
        ];

        drawn.Order().Should().Equal(Enum.GetValues<HudElement>(), "each element is drawn, and by one list only");
    }

    [Fact]
    public void EveryWindowIsRegisteredAndHasItsPlaceInTheOrders()
    {
        HudModalKind[] all = [.. Enum.GetValues<HudModalKind>().Where(kind => kind != HudModalKind.None)];

        foreach (HudModalKind kind in all)
        {
            _hud.Windows[kind].Should().NotBeNull($"{kind} needs a window");
            _hud.Windows[kind]!.Kind.Should().Be(kind);
        }

        HudComposition.WindowDrawPriority.ToArray().Order().Should().Equal(all);
    }

    [Fact]
    public void ASecondRegistrationOfAnElementIsRefused()
    {
        HudElementRegistry registry = new();
        _ = registry.Register(new RecordingElement(HudElement.Clock, []));

        Action again = () => registry.Register(new RecordingElement(HudElement.Clock, []));

        again.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("skin")]
    [InlineData("geometry")]
    [InlineData("text")]
    public void APassRunsOnlyThatPassOfEachElementInCompositionOrder(string pass)
    {
        List<(HudElement Element, string Pass)> calls = [];
        HudElementRegistry registry = new();
        foreach (HudElement element in Enum.GetValues<HudElement>())
        {
            _ = registry.Register(new RecordingElement(element, calls));
        }

        HudFrame frame = default;
        switch (pass)
        {
            case "skin":
                registry.DrawSkins(HudComposition.MainHud, null!, in frame);
                break;
            case "geometry":
                registry.DrawGeometries(HudComposition.MainHud, in frame);
                break;
            default:
                registry.DrawTexts(HudComposition.MainHud, null!, in frame);
                break;
        }

        calls.Should().Equal(HudComposition.MainHud.ToArray().Select(element => (element, pass)));
    }

    [Fact]
    public void LevelUpBanner_GeometryPass_DrawsNothingOfTheBountyTracker()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        HudFrame frame = default(HudFrame) with { World = world, ViewportWidth = 1280, ViewportHeight = 720 };

        _hud.Elements[HudElement.LevelUpBanner].DrawGeometry(in frame);

        world.ReceivedCalls().Should().BeEmpty("a hidden banner draws nothing, and the tracker's geometry is drawn by the tracker");
    }

    private sealed class RecordingElement(HudElement element, List<(HudElement Element, string Pass)> calls) : HudElementView
    {
        internal override HudElement Element => element;

        internal override void DrawSkin(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in HudFrame frame) => calls.Add((element, "skin"));

        internal override void DrawGeometry(in HudFrame frame) => calls.Add((element, "geometry"));

        internal override void DrawText(Carbon.Graphics.Batching.Sprites.SpriteBatch spriteBatch, in HudFrame frame) => calls.Add((element, "text"));
    }
}
