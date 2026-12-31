// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.ScreenshotTool;
using Carbon.ScreenshotTool.Previews;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A preview that shows nothing saves no picture and says why.</summary>
public sealed class CapturePreviewFailureTests
{
    [Fact]
    public void Apply_Death_StagesAFreshLootCountdownEveryFrame()
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        UiPreview death = PreviewList.Create(
            new PreviewSeed(QuietWorld.For<IWorldSession>(), hud, ToolWords.Read(static _ => null), "death", Argument: string.Empty));

        death.Update(40);
        DeathView? first = hud.State.DeathPreview;
        death.Update(41);

        hud.State.DeathPreview.Should().NotBe(first, "a countdown staged once runs on while the frames do not");
    }

    [Theory]
    [InlineData("inventory-tooltip:15")]
    [InlineData("inventory-split:15")]
    [InlineData("inventory-destroy:15")]
    [InlineData("item-break:15")]
    public void Failure_EmptySlot_SaysSo(string preview) =>
        Failure(Session(), preview).Should().Contain(preview).And.Contain("empty");

    [Theory]
    [InlineData("inventory-tooltip:")]
    [InlineData("inventory-tooltip:999")]
    [InlineData("inventory-split:x")]
    [InlineData("inventory-destroy:-1")]
    [InlineData("item-break:")]
    public void Failure_NoSuchSlot_SaysSo(string preview) =>
        Failure(Session(), preview).Should().Contain(preview).And.Contain("slot");

    [Theory]
    [InlineData("status-hover:")]
    [InlineData("status-hover:1")]
    [InlineData("status-details:x")]
    public void Failure_NoSuchStatus_SaysSo(string preview) =>
        Failure(Session(), preview).Should().Contain(preview).And.Contain("status");

    [Theory]
    [InlineData("inventory")]
    [InlineData("inventory-tooltip:2")]
    [InlineData("inventory-split:2")]
    [InlineData("item-break:2")]
    [InlineData("status-hover:0")]
    [InlineData("status-details:0")]
    public void Failure_SomethingToShow_IsNull(string preview) => Failure(Session(), preview).Should().BeNull();

    // One stack in slot 2 and one status on the player.
    private static SubstituteWorldSession Session()
    {
        SubstituteWorldSession session = new();
        session.Inventory[2] = new ItemSlot(ItemId: 3, Quantity: 1);
        session.Inner.LocalStatusEffects.Returns(new LocalStatusEffect[1]);
        return session;
    }

    private static string? Failure(SubstituteWorldSession session, string preview) =>
        PreviewList.Create(new PreviewSeed(session, Hud: null!, ToolWords.Read(static _ => null), preview, Argument: string.Empty)).Failure;
}
