// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The night-glass skin of windows, slots and menu buttons, and the title's entrance (docs/art/look.md).</summary>
public sealed class NightGlassSkinTests : IDisposable
{
    private static readonly RectangleF s_window = new(200f, 100f, 400f, 300f);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin;

    public NightGlassSkinTests()
    {
        _sprites = new SpriteBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
    }

    public void Dispose()
    {
        _skin.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Window_CastsASoftShadow_AroundThePanelOnly()
    {
        List<RectangleF> drawn = this.Window();

        drawn.Should().Contain(r => r.Y == s_window.Bottom && r.Bottom > s_window.Bottom + 10f, "the shadow falls below the panel");
        drawn.Should().Contain(new RectangleF(200f, 100f, 400f, 38f), "the header band is 38 units");
    }

    [Fact]
    public void Window_WithoutSoftShadows_DrawsNothingOutsideThePanel()
    {
        _skin.SoftShadows = false;

        this.Window().Should().OnlyContain(r => r.X >= s_window.X && r.Y >= s_window.Y && r.Right <= s_window.Right && r.Bottom <= s_window.Bottom);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 12)]
    public void GeometryDialog_CastsItsShadowOnlyWithSoftShadows(bool softShadows, int shadowStrips)
    {
        using GeometryBatch batch = new(_device);
        FieldInfo vertices = typeof(GeometryBatch).GetField("_vertexCount", BindingFlags.Instance | BindingFlags.NonPublic)!;

        batch.Begin();
        UiWindowFrame.DrawDialog(batch, in s_window, softShadows: false);
        int plain = (int)vertices.GetValue(batch)!;
        batch.End();
        batch.Begin();
        UiWindowFrame.DrawDialog(batch, in s_window, softShadows);
        int drawn = (int)vertices.GetValue(batch)!;
        batch.End();

        (drawn - plain).Should().Be(shadowStrips * 4);
    }

    [Fact]
    public void Slot_Hovered_GetsFourBracketsOutsideIt()
    {
        RectangleF cell = new(50f, 50f, 40f, 40f);
        ItemCellState empty = new() { Empty = true };
        int rest = this.Drawn(() => ItemCell.Draw(_sprites, _skin, in cell, in empty)).Count;
        List<RectangleF> hovered = this.Drawn(() => ItemCell.Draw(_sprites, _skin, in cell, empty with { Hover = true }));

        hovered.Should().HaveCount(rest + 8);
        hovered.Should().Contain(new RectangleF(48f, 48f, 8f, 2f));
        hovered.Should().Contain(new RectangleF(84f, 90f, 8f, 2f));
    }

    [Theory]
    [InlineData((int)MenuButtonStyle.Primary)]
    [InlineData((int)MenuButtonStyle.Secondary)]
    [InlineData((int)MenuButtonStyle.Quit)]
    [InlineData((int)MenuButtonStyle.Danger)]
    public void MenuButton_AtRest_WearsTheFillOfItsStyle(int style)
    {
        MenuButton button = new("x", (MenuButtonStyle)style);

        ColorRgba expected = (MenuButtonStyle)style switch
        {
            MenuButtonStyle.Primary => UiPalette.PrimaryFill,
            MenuButtonStyle.Danger => UiPalette.DangerFill,
            MenuButtonStyle.Secondary or MenuButtonStyle.Quit => UiPalette.ButtonFill,
            _ => throw new InvalidOperationException(),
        };
        button.ResolveFill().Should().Be(expected);
    }

    [Fact]
    public void MenuButton_Quit_TurnsRedOnlyUnderThePointer()
    {
        MenuButton button = new("x", MenuButtonStyle.Quit) { Bounds = new RectangleF(0f, 0f, 100f, 40f) };

        button.Update(new Vector2(10f, 10f), leftDown: false, leftPressed: false);

        button.ResolveFill().Should().Be(UiPalette.DangerFill);
    }

    [Fact]
    public void MenuButton_Arriving_MovesOnlyTheDrawing()
    {
        MenuButton button = new("x") { Bounds = new RectangleF(0f, 100f, 100f, 40f), Appear = 0.5f };

        button.ContentBounds().Y.Should().Be(105f);
        button.Bounds.Y.Should().Be(100f);
    }

    [Fact]
    public void TitleArrival_StaggersTheParts_AndEndsAtOne()
    {
        TitleEntrance.Arrival(0f, 0).Should().Be(0f);
        TitleEntrance.Arrival(TitleEntrance.StaggerSeconds, 1).Should().Be(0f, "the second part waits its turn");
        TitleEntrance.Arrival(0.1f, 0).Should().BeGreaterThan(TitleEntrance.Arrival(0.1f, 1));
        TitleEntrance.Arrival(TitleEntrance.PartSeconds + (3 * TitleEntrance.StaggerSeconds), 3).Should().BeApproximately(1f, 1e-4f);
    }

    private List<RectangleF> Window() => this.Drawn(() => UiWindowFrame.Draw(_sprites, _skin, in s_window, UiButtonState.Normal));

    private List<RectangleF> Drawn(Action draw)
    {
        _sprites.Begin();
        draw();

        // The batch keeps its quads to itself; read them before End hands them to the device.
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        int count = (int)typeof(SpriteBatch).GetField("_itemCount", Private)!.GetValue(_sprites)!;
        Array items = (Array)typeof(SpriteBatch).GetField("_items", Private)!.GetValue(_sprites)!;
        List<RectangleF> drawn = [];
        for (int i = 0; i < count; i++)
        {
            object item = items.GetValue(i)!;
            Vector3 topLeft = Corner(item, "VertexTL");
            Vector3 bottomRight = Corner(item, "VertexBR");
            drawn.Add(new RectangleF(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y));
        }

        _sprites.End();
        return drawn;
    }

    private static Vector3 Corner(object item, string name) => ((Vertex2D)item.GetType().GetField(name)!.GetValue(item)!).Position;
}
