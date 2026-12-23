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
        (float ox, float oy) = GuildVaultLayout.Origin(Width, Height);
        RectangleF close = UiWindowFrame.CloseRect(new RectangleF(ox, oy, GuildVaultLayout.PanelW, GuildVaultLayout.PanelH));

        GuildVaultLayout.CloseRect(ox, oy).Should().Be(close);
        GuildVaultLayout.HitTest(new Vector2(close.X + 1f, close.Y + 1f), Width, Height, log: false, out _)
            .Should().Be(GuildVaultTarget.Close);
    }

    [Fact]
    public void CutLogLine_UnderTheCursor_GivesTheWholeLine()
    {
        GuildVaultContents vault = new(2, 27, 10_000L, 10_000L, 35_000L, 5, new ItemSlot[54], [new GuildVaultLine("Ann", GuildVaultLogKind.Donate, 0u, 100L, 5L)]);
        GuildVaultLabels labels = new();
        using BitmapFont font = CreateFont();
        labels.Refresh(vault, -1, Substitute.For<IWorldInventoryView>(), font, logWidth: 30f);
        Vector2 onFirstRow = GuildVaultLayout.LogRowRect(0f, 0f, 0).Center;

        string? full = GuildVaultModalWidget.CutLogLine(labels, 0, 0f, 0f, onFirstRow, out RectangleF row);

        labels.Log[0].Should().NotBe(labels.FullLog[0]);
        full.Should().Be(labels.FullLog[0]);
        row.Should().Be(GuildVaultLayout.LogRowRect(0f, 0f, 0));
        GuildVaultModalWidget.CutLogLine(labels, 0, 0f, 0f, null, out _).Should().BeNull();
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
