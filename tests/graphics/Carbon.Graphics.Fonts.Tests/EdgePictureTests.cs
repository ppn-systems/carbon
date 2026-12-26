// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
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
    private const int LetterSpace = 28;
    private static readonly string[] s_lines = ["Người chơi Đặng Thị Ế", "ắ ọ ữ ỹ Ẫ", "1,234 +56"];
    private static readonly Vector2 s_origin = new(6f, 4f);
    private static readonly Vector2[] s_around =
        [new(-1f, -1f), new(0f, -1f), new(1f, -1f), new(-1f, 0f), new(1f, 0f), new(-1f, 1f), new(0f, 1f), new(1f, 1f)];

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

    [Theory]
    [MemberData(nameof(Faces))]
    public void An_edge_equals_the_eight_copies_it_replaces(string file)
    {
        using BitmapFont font = Bake(file, 1f, out byte[] atlas);

        // A letter at a time, each at a whole position: inside a line a pen that stands on half a pixel rounds each copy
        // its own way, and the copies lean to one side.
        TextPicture baked = this.Letters(font, atlas, 1f, (batch, letter, at) =>
            batch.DrawOutlinedString(font, letter, at, ColorRgba.White, ColorRgba.Black));
        TextPicture copies = this.Letters(font, atlas, 1f, (batch, letter, at) =>
        {
            foreach (Vector2 offset in s_around)
            {
                batch.DrawString(font, letter, at + offset, ColorRgba.Black);
            }

            batch.DrawString(font, letter, at, ColorRgba.White);
        });

        baked.LargestDifference(copies).Should().BeLessThanOrEqualTo(2);
    }

    [Theory]
    [MemberData(nameof(Faces))]
    public void An_edge_of_two_texels_fills_the_holes_of_the_copies(string file)
    {
        const float Scale = 2f;
        using BitmapFont font = Bake(file, Scale, out byte[] atlas);
        ColorRgba none = new(255, 255, 255, 0);

        TextPicture edge = this.Outlined(font, atlas, Scale, none, ColorRgba.Black);
        TextPicture copies = this.Copies(font, atlas, Scale, face: none);
        TextPicture face = this.Picture(font, atlas, Scale, (batch, line, at) => batch.DrawString(font, s_lines[line], at, ColorRgba.White));

        int thinner = 0;
        int filled = 0;
        int strays = 0;
        for (int y = 0; y < edge.Height; y++)
        {
            for (int x = 0; x < edge.Width; x++)
            {
                thinner = Math.Max(thinner, copies.Alpha(x, y) - edge.Alpha(x, y));
                filled += edge.Alpha(x, y) - copies.Alpha(x, y) > 128 ? 1 : 0;
                strays += edge.Alpha(x, y) > 0 && !HasFaceWithin(face, x, y, 2) ? 1 : 0;
            }
        }

        thinner.Should().BeLessThanOrEqualTo(2, "the edge is nowhere less than the copies gave");
        filled.Should().BePositive("the copies left holes between them and the face");
        strays.Should().Be(0, "the edge reaches two texels from the face and no further");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void A_translucent_edge_is_never_darker_than_its_colour(float scale)
    {
        using BitmapFont font = Bake("inter_semibold.ttf", scale, out byte[] atlas);

        // Letters standing apart: the edges of two neighbours in a word do lie on each other.
        TextPicture edge = this.Letters(font, atlas, scale, (batch, letter, at) =>
            batch.DrawOutlinedString(font, letter, at, new ColorRgba(255, 255, 255, 0), new ColorRgba(0, 0, 0, 128)));

        int darkest = 0;
        for (int y = 0; y < edge.Height; y++)
        {
            for (int x = 0; x < edge.Width; x++)
            {
                darkest = Math.Max(darkest, edge.Alpha(x, y));
            }
        }

        darkest.Should().Be(128);
    }

    [Fact]
    public void The_edges_lie_under_all_faces()
    {
        using BitmapFont font = Bake("inter_semibold.ttf", 1f, out _);
        ColorRgba edge = new(1, 2, 3, 255);

        uint[] colours = [.. this.Quads(batch => batch.DrawOutlinedString(font, "Ay Ế", Vector2.Zero, ColorRgba.White, edge)).Colours];

        colours.Should().Equal([.. Enumerable.Repeat(edge.PackedValue, 3), .. Enumerable.Repeat(ColorRgba.White.PackedValue, 3)]);
    }

    [Fact]
    public void A_text_of_two_thousand_letters_is_one_draw_call()
    {
        using BitmapFont font = Bake("inter_semibold.ttf", 1f, out _);
        string text = new('a', 2000);

        (int draws, IReadOnlyList<uint> colours) = this.Quads(batch => batch.DrawOutlinedString(font, text, Vector2.Zero, ColorRgba.White, ColorRgba.Black));

        colours.Should().HaveCount(4000);
        draws.Should().Be(1);
    }

    public static TheoryData<string> Faces() => new()
    {
        "roboto_condensed_bold.ttf",
        "playfair_display_sc_bold.ttf",
        "inter_medium.ttf",
        "inter_semibold.ttf",
        "uncial_antiqua.ttf",
        "cinzel_bold.ttf",
    };

    // The draw calls a frame of these sprites makes, and the colour of each quad in the order drawn.
    private (int Draws, IReadOnlyList<uint> Colours) Quads(Action<SpriteBatch> draw)
    {
        using SpriteBatch batch = new(_device);
        IReadOnlyList<object> sent = HeadlessGl.CaptureDraws(() =>
        {
            batch.Begin();
            draw(batch);
            batch.End();
        });
        List<uint> colours = [];
        foreach (HeadlessGl.BufferUpload upload in sent.OfType<HeadlessGl.BufferUpload>().Where(static upload => upload.Target == (uint)BufferTargetARB.ArrayBuffer))
        {
            for (int at = 8; at < upload.Bytes.Length; at += 80)
            {
                colours.Add(BitConverter.ToUInt32(upload.Bytes, at));
            }
        }

        return (sent.OfType<HeadlessGl.Draw>().Count(), colours);
    }

    private static bool HasFaceWithin(TextPicture face, int x, int y, int reach)
    {
        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                if (face.Alpha(x + dx, y + dy) > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private TextPicture Outlined(BitmapFont font, byte[] atlas, float scale, ColorRgba face, ColorRgba edge) =>
        this.Picture(font, atlas, scale, (batch, line, at) => batch.DrawOutlinedString(font, s_lines[line], at, face, edge));

    // Every letter of the lines on a place of its own, far enough apart that nothing of one reaches another.
    private TextPicture Letters(BitmapFont font, byte[] atlas, float scale, Action<SpriteBatch, ReadOnlySpan<char>, Vector2> letter) => TextPicture.Of(
        _device,
        atlas,
        font.Texture.Width,
        font.Texture.Height,
        scale,
        (int)(LetterSpace * s_lines.Max(static line => line.Length) * scale),
        (int)(LineHeight * s_lines.Length * scale),
        batch =>
        {
            for (int line = 0; line < s_lines.Length; line++)
            {
                for (int i = 0; i < s_lines[line].Length; i++)
                {
                    letter(batch, s_lines[line].AsSpan(i, 1), s_origin + new Vector2(i * LetterSpace, line * LineHeight));
                }
            }
        });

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
    private TextPicture Copies(BitmapFont font, byte[] atlas, float scale, ColorRgba? face = null) => this.Picture(font, atlas, scale, (batch, line, at) =>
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

        batch.DrawString(font, s_lines[line], at, face ?? ColorRgba.White);
    });
}
