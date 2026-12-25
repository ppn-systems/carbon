// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Social;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The guild vault window on the night-glass parts (docs/art/hud-ui.md).</summary>
public sealed class GuildVaultNightGlassTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void CloseButton_AtTheSharedFramePlace_IsHitWhereItIsDrawn()
    {
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);
        RectangleF close = UiWindowFrame.CloseRect(layout.Window);

        layout.Close.Should().Be(close);
        layout.HitTest(new Vector2(close.X + 1f, close.Y + 1f), log: false, confirming: -1, out _).Should().Be(GuildVaultTarget.Close);
    }

    [Fact]
    public void TheWindow_FitsTheCanvas_AndNothingOfItOverlaps()
    {
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);

        layout.Window.Should().Be(new RectangleF(434f, 23f, 412f, 674f));
        layout.Rooms.SlotRect(53).Bottom.Should().BeLessThanOrEqualTo(layout.Body.Bottom - 12f);
        layout.LogRow(GuildVaultLayout.LogRows - 1).Bottom.Should().BeLessThanOrEqualTo(layout.Body.Bottom);
        layout.Bag.Card.Bottom.Should().Be(layout.Window.Bottom - 16f);
        layout.Donate(2).Right.Should().BeLessThanOrEqualTo(layout.Level.Right - 12f);
    }

    [Fact]
    public void WhileADonationIsAskedAbout_OnlyConfirmAndCancelStandThere()
    {
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);
        Vector2 second = layout.Donate(1).Center;

        layout.HitTest(second, log: false, confirming: -1, out int asked).Should().Be(GuildVaultTarget.Donate);
        layout.HitTest(second, log: false, confirming: 0, out int confirmed).Should().Be(GuildVaultTarget.Donate);
        layout.HitTest(layout.Cancel.Center, log: false, confirming: 0, out _).Should().Be(GuildVaultTarget.Cancel);
        asked.Should().Be(1);
        confirmed.Should().Be(0, "Confirm sends the donation that was asked about, wherever it was pressed");
    }

    [Theory]
    [InlineData(1, 18, 18, 2)]
    [InlineData(1, 18, 53, 5)]
    [InlineData(2, 27, 27, 3)]
    [InlineData(4, 45, 53, 5)]
    public void ALockedRoom_TellsTheLevelThatOpensIt(int level, int slots, int room, int expected) =>
        GuildVaultText.OpeningLevel(new GuildVaultContents((byte)level, (byte)slots, 0L, 0L, 1L, 5, new ItemSlot[54], []), room).Should().Be(expected);

    [Fact]
    public void Gold_ReadsAsInEveryOtherWindow() =>
        GuildVaultText.DonateLabel(new GuildVaultContents(1, 18, 15L, 0L, 50_000L, 5, new ItemSlot[54], []), 2, confirming: true)
            .Should().Contain("49,985");

    [Fact]
    public void CutLogLine_UnderTheCursor_GivesTheWholeLine()
    {
        GuildVaultContents vault = new(2, 27, 10_000L, 10_000L, 35_000L, 5, new ItemSlot[54], [new GuildVaultLine("Ann", GuildVaultLogKind.Donate, 0u, 100L, 5L)]);
        GuildVaultViewState view = new();
        using BitmapFont font = CreateFont();
        view.Labels.Refresh(vault, -1, Substitute.For<IWorldInventoryView>(), font, logWidth: 30f);
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);

        string? full = GuildVaultRoomsCard.CutLine(view, in layout, layout.LogRow(0).Center, out RectangleF row);

        view.Labels.Log[0].Should().NotBe(view.Labels.FullLog[0]);
        full.Should().Be(view.Labels.FullLog[0]);
        row.Should().Be(layout.LogRow(0));
        GuildVaultRoomsCard.CutLine(view, in layout, null, out _).Should().BeNull();
    }

    private static BitmapFont CreateFont()
    {
        BitmapFontAtlas atlas = new(Substitute.For<ITexture>());
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        return new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
    }
}
