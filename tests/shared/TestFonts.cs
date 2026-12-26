// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Device;

namespace Carbon.Testing;

/// <summary>Real fonts for tests: baked by the game's own loader on a device without a window.</summary>
internal static class TestFonts
{
    // A device keeps the state it set last, so each test thread has its own.
    private static readonly ThreadLocal<GraphicsDevice> s_device = new(static () => new GraphicsDevice(HeadlessGl.Create()));

    /// <summary>Reads a file of <c>resources/fonts</c>.</summary>
    public static byte[] Read(string file) => File.ReadAllBytes(Path.Combine(RepositoryPaths.Root, "resources", "fonts", file));

    /// <summary>Bakes <paramref name="faces"/>, the Latin ranges of the game unless <paramref name="ranges"/> says else.</summary>
    public static BitmapFont Bake(IReadOnlyList<FontFaceSource> faces, float scale = 1f, IReadOnlyList<CodePointRange>? ranges = null) =>
        TrueTypeFontLoader.CreateFromTrueType(
            "test",
            s_device.Value!,
            faces,
            ranges ?? UnicodeGlyphRanges.LatinFull,
            scale);

    /// <summary>Bakes as <see cref="Bake"/> and also gives the coverage of the atlas, one byte a texel.</summary>
    public static BitmapFont BakeWithPixels(
        IReadOnlyList<FontFaceSource> faces,
        out byte[] pixels,
        float scale = 1f,
        IReadOnlyList<CodePointRange>? ranges = null)
    {
        BitmapFont? font = null;
        byte[] rgba = HeadlessGl.CapturePixels(() => font = Bake(faces, scale, ranges));
        pixels = new byte[rgba.Length / 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = rgba[(i * 4) + 3];
        }

        return font!;
    }

    /// <summary>Gets the glyph baked for <paramref name="codePoint"/> itself, not the fallback glyph.</summary>
    public static bool TryGetOwnGlyph(BitmapFont font, int codePoint, out FontGlyph glyph) =>
        font.Atlas.TryGetGlyph((char)codePoint, out glyph) && glyph.Character == codePoint;

    /// <summary>Gets the glyph of <paramref name="character"/>, which the font must hold.</summary>
    public static FontGlyph Glyph(BitmapFont font, char character) =>
        TryGetOwnGlyph(font, character, out FontGlyph glyph)
            ? glyph
            : throw new InvalidOperationException($"The font has no glyph for '{character}'.");
}
