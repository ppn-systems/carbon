// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.App.Ui.Fonts;

/// <summary>
/// Bakes the fonts of the game into a <see cref="GameFontSet"/> for a language and a UI scale, from the files of
/// <see cref="GameFontFiles"/>, or with <see cref="EmbeddedPixelFont"/> when there is no file.
/// </summary>
public static class GameFontLoader
{
    private const float FallbackPixelSize = 16f;
    private const float HeadingScale = 1.25f;
    private const float WordmarkScale = 3f;
    private const float MediumNumberSize = 24f;
    private const float LargeNumberSize = 40f;

    /// <summary>
    /// Loads all 4 curated semantic font roles (<see cref="GameFontSet"/>) baked for <paramref name="uiScale"/>,
    /// with one atlas for all roles that name the same stack.
    /// </summary>
    public static GameFontSet LoadFontSet(IGraphicsDevice device, LocaleInfo? locale, float uiScale) =>
        LoadFontSet(device, ResourcePathLocator.Machine(), locale, uiScale);

    /// <summary>The same, with the font files searched for in <paramref name="resources"/>.</summary>
    public static GameFontSet LoadFontSet(IGraphicsDevice device, ResourceRoots resources, LocaleInfo? locale, float uiScale)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(resources);

        LocaleInfo active = locale ?? GameText.Current.Locale;
        string? directory = GameFontFiles.TryFindDirectory(resources);
        GameFontFiles? files = directory is null ? null : new GameFontFiles(directory);
        using FontStackCache roles = new();
        using FontStackCache captions = new();
        using FontStackCache wordmarks = new();
        using FontStackCache headings = new();

        BitmapFont Role(GameFontRole role) =>
            roles.Get(GameFontFiles.Stack(active, role), () => BakeRole(device, files, active, role, uiScale));

        BitmapFont Caption(GameFontRole role, BitmapFont full) =>
            captions.Find(
                GameFontFiles.Stack(active, role),
                () => BakeSized(device, files, active, role, "caption", UiMetrics.CaptionScale, uiScale)) ?? full;

        BitmapFont ui = Role(GameFontRole.Ui);
        BitmapFont display = Role(GameFontRole.Display);
        BitmapFont arcane = Role(GameFontRole.Arcane);
        BitmapFont numeric = Role(GameFontRole.Numeric);
        BitmapFont caption = Caption(GameFontRole.Ui, ui);
        BitmapFont numericCaption = Caption(GameFontRole.Numeric, numeric);

        // A cache of its own: the wordmark is ASCII at three times the size, so no role may share it.
        BitmapFont wordmark = GameText.Current.Wordmark is { } face
            ? wordmarks.Find([face], () => BakeWordmark(device, files, face, uiScale)) ?? ui
            : ui;
        // Headings are baked at their own size, so a page's first line is as sharp as the rest of it.
        BitmapFont heading = headings.Find(
            GameFontFiles.Stack(active, GameFontRole.Display),
            () => BakeSized(device, files, active, GameFontRole.Display, "heading", HeadingScale, uiScale)) ?? display;
        GameFontSet result = new(ui, display, arcane, numeric, wordmark, caption, numericCaption) { Heading = heading };
        roles.Release();
        captions.Release();
        wordmarks.Release();
        headings.Release();
        return result;
    }

    /// <summary>
    /// Loads the faces of the numbers over the world, baked for <paramref name="uiScale"/> at 24 and 40 units.
    /// </summary>
    public static NumberFontSet LoadNumberFonts(IGraphicsDevice device, LocaleInfo? locale, float uiScale) =>
        LoadNumberFonts(device, ResourcePathLocator.Machine(), locale, uiScale);

    /// <summary>The same, with the font files searched for in <paramref name="resources"/>.</summary>
    public static NumberFontSet LoadNumberFonts(IGraphicsDevice device, ResourceRoots resources, LocaleInfo? locale, float uiScale)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(resources);

        LocaleInfo active = locale ?? GameText.Current.Locale;
        string? directory = GameFontFiles.TryFindDirectory(resources);
        GameFontFiles? files = directory is null ? null : new GameFontFiles(directory);
        BitmapFont medium = BakeNumber(device, files, active, MediumNumberSize, UnicodeGlyphRanges.LatinFull, uiScale);
        BitmapFont large = BakeNumber(device, files, active, LargeNumberSize, UnicodeGlyphRanges.Ascii, uiScale);
        return new NumberFontSet(medium, large);
    }

    /// <summary>
    /// Loads the full <see cref="GameFontSet"/> baked at <paramref name="uiScale"/> and shared 1x1 white pixel texture.
    /// </summary>
    public static (GameFontSet FontSet, Texture2D WhitePixel) LoadSet(IGraphicsDevice device, float uiScale = 1f) =>
        LoadSet(device, ResourcePathLocator.Machine(), uiScale);

    /// <summary>The same, with the font files searched for in <paramref name="resources"/>.</summary>
    public static (GameFontSet FontSet, Texture2D WhitePixel) LoadSet(IGraphicsDevice device, ResourceRoots resources, float uiScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(device);

        Texture2D whitePixel = LoadWhitePixel(device);
        try
        {
            return (LoadFontSet(device, resources, locale: null, uiScale), whitePixel);
        }
        catch
        {
            whitePixel.Dispose();
            throw;
        }
    }

    /// <summary>Loads the 1x1 white texture.</summary>
    public static Texture2D LoadWhitePixel(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Texture2D whitePixel = new(device.Gl, device.StateCache, 1, 1, TextureFormat.Rgba8, TextureFilter.Nearest, TextureWrap.ClampToEdge);
        ReadOnlySpan<byte> white = [255, 255, 255, 255];
        whitePixel.SetData(white);
        return whitePixel;
    }

    // A role whose files are missing takes the UI's faces, then any face, then the font in the program.
    private static BitmapFont BakeRole(IGraphicsDevice device, GameFontFiles? files, LocaleInfo active, GameFontRole role, float uiScale)
    {
        if (files is not null)
        {
            List<FontFaceSource> faces = files.Faces(active, role);
            if (faces.Count > 0)
            {
                return TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:{role}", device, faces, UnicodeGlyphRanges.LatinFull, uiScale);
            }

            if (role != GameFontRole.Ui)
            {
                List<FontFaceSource> uiFaces = files.Faces(active);
                if (uiFaces.Count > 0)
                {
                    return TrueTypeFontLoader.CreateFromTrueType(active.Code, device, uiFaces, UnicodeGlyphRanges.LatinFull, uiScale);
                }
            }

            if (files.AnyFace(FallbackPixelSize) is { } any)
            {
                return TrueTypeFontLoader.CreateFromTrueType(any.Name, device, [any], UnicodeGlyphRanges.Ascii, uiScale);
            }
        }

        return EmbeddedPixelFont.Create(device);
    }

    // The numeric stack at a size of its own, so that a number is drawn as it was baked.
    private static BitmapFont BakeNumber(
        IGraphicsDevice device, GameFontFiles? files, LocaleInfo active, float size, IReadOnlyList<CodePointRange> ranges, float uiScale)
    {
        List<FontFaceSource>? faces = files?.Faces(active, GameFontRole.Numeric);
        if (faces is null || faces.Count == 0)
        {
            return EmbeddedPixelFont.Create(device);
        }

        for (int i = 0; i < faces.Count; i++)
        {
            faces[i] = new FontFaceSource(faces[i].Name, faces[i].Data, size);
        }

        return TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:numbers:{size}", device, faces, ranges, uiScale);
    }

    // The role's stack at a share of its configured size, so text drawn at scale 1 is rasterized for its own size
    // rather than scaled.
    private static BitmapFont? BakeSized(
        IGraphicsDevice device, GameFontFiles? files, LocaleInfo active, GameFontRole role, string name, float share, float uiScale)
    {
        List<FontFaceSource>? faces = files?.Faces(active, role);
        if (faces is null || faces.Count == 0)
        {
            return null;
        }

        for (int i = 0; i < faces.Count; i++)
        {
            FontFaceSource face = faces[i];
            faces[i] = new FontFaceSource(face.Name, face.Data, MathF.Round(face.PixelSize * share));
        }

        return TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:{role}:{name}", device, faces, UnicodeGlyphRanges.LatinFull, uiScale);
    }

    // The game's name is ASCII, drawn large: one face for every language, baked at three times its size.
    private static BitmapFont? BakeWordmark(IGraphicsDevice device, GameFontFiles? files, LocaleFontFace face, float uiScale) =>
        files?.Face(face) is { } source
            ? TrueTypeFontLoader.CreateFromTrueType("wordmark", device, [source], UnicodeGlyphRanges.Ascii, uiScale * WordmarkScale)
            : null;
}
