// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 264: what the skin uploads and draws with the shipped art, recorded before it is split.</summary>
public sealed class SkinRecordTests : IDisposable
{
    private static readonly RectangleF[] s_bounds =
    [
        new(10.3f, 20.7f, 201.4f, 133.6f),
        new(33.5f, 44.5f, 40.25f, 22.75f),
        new(5.2f, 6.8f, 9.4f, 7.6f),
        new(100.6f, 100.6f, 2f, 2f),
        new(3.3f, 3.3f, 0.4f, 0.2f),
    ];

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin = null!;
    private readonly byte[] _atlas;

    public SkinRecordTests()
    {
        _sprites = new SpriteBatch(_device);
        NineSliceUiSkin? skin = null;
        _atlas = HeadlessGl.CapturePixels(() => skin = NineSliceUiSkin.Load(_device));
        _skin = skin!;
    }

    public void Dispose()
    {
        _skin.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Atlas_IsUnchanged() => $"{_atlas.Length} {Hash(_atlas)}".Should().Be("60000 40DE5D78CD1CAC84");

    [Theory]
    [InlineData(1f, false, false, "2016 AFF35DD238D23CD5")]
    [InlineData(1f, false, true, "2373 9E9CE9D32BEAD6B9")]
    [InlineData(1f, true, false, "1222 8D3EE45773BCBCD2")]
    [InlineData(1f, true, true, "1579 5FF205FD5638DAB4")]
    [InlineData(1.25f, false, false, "2016 2F9E03A27177F92D")]
    [InlineData(1.25f, false, true, "2373 62EE31D091C8E639")]
    [InlineData(1.25f, true, false, "1222 5299276F3F341E1C")]
    [InlineData(1.25f, true, true, "1579 ADBBD9CC7E58244B")]
    [InlineData(1.5f, false, false, "2016 BA59FEBA1EDDF861")]
    [InlineData(1.5f, false, true, "2373 861919929E590E4C")]
    [InlineData(1.5f, true, false, "1222 96C8C0FFFAA45096")]
    [InlineData(1.5f, true, true, "1579 E08857EE9A06F8ED")]
    [InlineData(2f, false, false, "2016 D43EA406FCE360DA")]
    [InlineData(2f, false, true, "2373 FCFA71082604A281")]
    [InlineData(2f, true, false, "1222 B810DE36420128C2")]
    [InlineData(2f, true, true, "1579 981967104F5C78AF")]
    public void Sprites_AreUnchanged(float scale, bool flat, bool softShadows, string record)
    {
        _skin.PixelScale = scale;
        _skin.Requests.Flat = flat;
        _skin.Requests.SoftShadows = softShadows;
        List<byte> recorded = [];
        int quads = 0;
        foreach (RectangleF bounds in s_bounds)
        {
            _sprites.Begin();
            this.DrawAll(bounds);
            quads += BatchContents.SpriteCount(_sprites);
            recorded.AddRange(BatchContents.SpriteVertexBytes(_sprites));
            _sprites.End();
        }

        using GeometryBatch batch = new(_device);
        foreach (RectangleF bounds in s_bounds)
        {
            batch.Begin();
            UiWindowFrame.DrawDialog(batch, in bounds, softShadows);
            foreach (Carbon.Graphics.Batching.Vertices.VertexColor vertex in BatchContents.Vertices(batch))
            {
                recorded.AddRange(BitConverter.GetBytes(vertex.Position.X));
                recorded.AddRange(BitConverter.GetBytes(vertex.Position.Y));
                recorded.AddRange(BitConverter.GetBytes(vertex.Color));
            }

            batch.End();
        }

        $"{quads} {Hash([.. recorded])}".Should().Be(record);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..16];

    private void DrawAll(RectangleF bounds)
    {
        ColorRgba tint = new(10, 200, 30, 250);
        ColorRgba none = new(1, 1, 1, 0);
        for (int style = 0; style <= 6; style++)
        {
            _skin.DrawPanel(_sprites, (UiPanelStyle)style, in bounds, tint, UiPalette.BorderActive);
            _skin.DrawPanel(_sprites, (UiPanelStyle)style, in bounds, none, tint);
            _skin.DrawPanel(_sprites, (UiPanelStyle)style, in bounds, tint, none);
        }

        _skin.DrawFill(_sprites, in bounds, tint);
        for (int side = 0; side < 4; side++)
        {
            _skin.DrawEdge(_sprites, in bounds, (UiSide)side, 1.5f, tint);
        }

        _skin.DrawRing(_sprites, in bounds, 3f, tint);
        _skin.DrawOutline(_sprites, in bounds, tint);
        _skin.DrawWindow(_sprites, in bounds, tint);
        _skin.DrawWindow(_sprites, in bounds, tint, 100);
        _skin.DrawCard(_sprites, in bounds, tint);
        _skin.DrawCard(_sprites, in bounds, tint, 100);
        _skin.DrawSlot(_sprites, in bounds, UiPalette.SlotFill, tint);
        foreach (ColorRgba fill in new[] { UiPalette.ConfirmFill, UiPalette.ConfirmHoverFill, UiPalette.SlotHoverFill, UiPalette.CardFill, UiPalette.SlotFill, tint })
        {
            _skin.DrawButton(_sprites, in bounds, fill, tint);
            _skin.DrawInset(_sprites, in bounds, fill, tint);
        }

        UiBrackets.Draw(_sprites, _skin, in bounds, tint);
        foreach (UiButtonState close in new[] { UiButtonState.Normal, UiButtonState.Hover, UiButtonState.Pressed })
        {
            UiWindowFrame.Draw(_sprites, _skin, in bounds, close);
            UiWindowFrame.Draw(_sprites, _skin, in bounds, close, 1.25f);
        }

        UiWindowFrame.DrawDialog(_sprites, _skin, in bounds);
    }
}
