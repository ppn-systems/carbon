// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Fonts.Tests;

/// <summary>
/// The baked edge against the picture it replaces (ADR-146): an outline made by drawing the text eight more times, one
/// layout unit around its place. Those copies live on here only.
/// </summary>
public sealed class EdgePictureTests : IDisposable
{
    private const float PixelSize = 16f;
    private const int PictureWidth = 220;
    private const int LineHeight = 28;
    private static readonly string[] s_lines = ["Người chơi Đặng Thị Ế", "ắ ọ ữ ỹ Ẫ", "1,234 +56"];
    private static readonly Vector2 s_origin = new(6f, 4f);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    [Theory]
    [InlineData("roboto_condensed_bold.ttf", 1f, "ccd40e6249b4841b")]
    [InlineData("roboto_condensed_bold.ttf", 2f, "68701af5375ecc9b")]
    [InlineData("playfair_display_sc_bold.ttf", 1f, "34327812d200fc67")]
    [InlineData("playfair_display_sc_bold.ttf", 2f, "a94e3ab1bc7f4f05")]
    [InlineData("inter_medium.ttf", 1f, "07a7bd03afdbeffc")]
    [InlineData("inter_medium.ttf", 2f, "caa9166bfbd1642c")]
    [InlineData("inter_semibold.ttf", 1f, "73c241cea8f304de")]
    [InlineData("inter_semibold.ttf", 2f, "28f94d806fe4b31d")]
    [InlineData("uncial_antiqua.ttf", 1f, "8ec65031bb987c91")]
    [InlineData("uncial_antiqua.ttf", 2f, "6be0d68ab2646561")]
    [InlineData("cinzel_bold.ttf", 1f, "5064c972c42bdf40")]
    [InlineData("cinzel_bold.ttf", 2f, "1eb5198daf8e24b1")]
    public void The_picture_of_the_copies_is_the_recorded_one(string file, float scale, string expected)
    {
        using BitmapFont font = Bake(file, scale, out byte[] atlas);

        TextPicture.Digest(this.Copies(font, atlas, scale)).Should().Be(expected);
    }

    private static BitmapFont Bake(string file, float scale, out byte[] atlas) => TestFonts.BakeWithPixels(
        [
            new FontFaceSource(file, TestFonts.Read(file), PixelSize),
            new FontFaceSource("inter_semibold.ttf", TestFonts.Read("inter_semibold.ttf"), PixelSize),
        ],
        out atlas,
        scale);

    private TextPicture Picture(BitmapFont font, byte[] atlas, float scale, Action<SpriteBatch, int, Vector2> line) => TextPicture.Of(
        _device,
        atlas,
        font.Texture.Width,
        font.Texture.Height,
        scale,
        (int)(PictureWidth * scale),
        (int)(LineHeight * s_lines.Length * scale),
        batch =>
        {
            for (int i = 0; i < s_lines.Length; i++)
            {
                line(batch, i, s_origin + new Vector2(0f, i * LineHeight));
            }
        });

    // Black copies at the eight places around, then the white face.
    private TextPicture Copies(BitmapFont font, byte[] atlas, float scale) => this.Picture(font, atlas, scale, (batch, line, at) =>
    {
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                if (x != 0 || y != 0)
                {
                    batch.DrawString(font, s_lines[line], at + new Vector2(x, y), ColorRgba.Black);
                }
            }
        }

        batch.DrawString(font, s_lines[line], at, ColorRgba.White);
    });
}
