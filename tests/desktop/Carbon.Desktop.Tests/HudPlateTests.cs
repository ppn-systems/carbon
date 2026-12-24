// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The one plate of the HUD: its layers, and that drawing it adds no draw of its own.</summary>
public sealed class HudPlateTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin;

    public HudPlateTests()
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
    public void Draw_Plain_IsShadowGlassHairlineAndTopLight()
    {
        List<RectangleF> drawn = this.Drawn(default, default);

        // Shadow strip, glass, four hairline edges, top light.
        drawn.Should().HaveCount(7);
        drawn[0].Should().Be(new RectangleF(100f, 80f, 200f, HudPlate.ShadowOffset), "the shadow shows below the plate only");
        drawn[1].Should().Be(new RectangleF(100f, 40f, 200f, 40f));
        drawn[6].Should().Be(new RectangleF(101f, 41f, 198f, 1f));
    }

    [Fact]
    public void Draw_AccentAndEdge_AddATopLineAndALeftBar()
    {
        List<RectangleF> drawn = this.Drawn(UiPalette.Ember, UiPalette.DangerText);

        drawn.Should().HaveCount(9);
        drawn[7].Should().Be(new RectangleF(100f, 40f, 200f, HudPlate.AccentHeight));
        drawn[8].Should().Be(new RectangleF(100f, 40f, HudPlate.EdgeWidth, 40f));
    }

    private List<RectangleF> Drawn(ColorRgba accent, ColorRgba edge)
    {
        _sprites.Begin();
        HudPlate.Draw(_sprites, _skin, new RectangleF(100f, 40f, 200f, 40f), accent, edge);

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
