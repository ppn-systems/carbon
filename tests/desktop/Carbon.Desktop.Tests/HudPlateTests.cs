// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Ui.Skin;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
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
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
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

    [Fact]
    public void Draw_UnderTheGround_KeepsItsPlaceAndBreaksOnlyItsHairline()
    {
        List<RectangleF> above = this.Drawn(default, default);
        _skin.Mood = new UnderworldMood(1f, 1f);

        List<RectangleF> below = this.Drawn(default, default);

        below[0].Should().Be(above[0], "the shadow stays");
        below[1].Should().Be(above[1], "the glass stays");
        below.Should().HaveCountGreaterThan(above.Count, "the hairline is broken into parts");
        below.Should().OnlyContain(quad => quad.X >= 100f && quad.Right <= 300f && quad.Y >= 40f && quad.Bottom <= 80f + HudPlate.ShadowOffset);
    }

    private List<RectangleF> Drawn(ColorRgba accent, ColorRgba edge)
    {
        _sprites.Begin();
        HudPlate.Draw(_sprites, _skin, new RectangleF(100f, 40f, 200f, 40f), accent, edge);

        // Read the quads before End hands them to the device.
        List<RectangleF> drawn = BatchContents.SpriteBounds(_sprites);

        _sprites.End();
        return drawn;
    }
}
