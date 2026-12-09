// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Ui.Fonts;

/// <summary>
/// Loads the game's rasterized UI font for the active locale's font stack (<c>resources/localization/locales.json</c>, ADR-023 D5)
/// from <c>resources/fonts</c> (with an automatic embedded crisp pixel fallback when running outside asset folders) and allocates
/// the shared 1x1 white pixel texture on <see cref="IGraphicsDevice"/>.
/// </summary>
public static class GameFontLoader
{
    private const int CellSize = 8;
    private const int Columns = 16;
    private const int FallbackAtlasWidth = Columns * CellSize;
    private const int FallbackAtlasHeight = 6 * CellSize;

    /// <summary>Searches standard runtime directories for the game's bundled TrueType font.</summary>
    public static string? TryFindFontPath() =>
        ResourcePathLocator.TryFind(
            fontsDir =>
            {
                if (!Directory.Exists(fontsDir))
                {
                    return null;
                }

                string preferred = Path.Combine(fontsDir, "inter_medium.ttf");
                if (File.Exists(preferred))
                {
                    return preferred;
                }

                string[] ttfFiles = Directory.GetFiles(fontsDir, "*.ttf");
                return ttfFiles.Length > 0 ? ttfFiles[0] : null;
            },
            "fonts");

    /// <summary>Searches standard runtime directories for <c>resources/fonts</c>.</summary>
    /// <returns>The fonts directory, or <see langword="null"/> when not found.</returns>
    public static string? TryFindFontsDirectory()
    {
        string? path = TryFindFontPath();
        return path is null ? null : Path.GetDirectoryName(path);
    }

    /// <summary>
    /// Builds the ordered UI face stack of <paramref name="locale"/> from the files present in <paramref name="fontsDirectory"/>.
    /// Missing files are skipped.
    /// </summary>
    /// <param name="locale">The locale whose font stack to load.</param>
    /// <param name="fontsDirectory">The <c>resources/fonts</c> directory.</param>
    /// <returns>The faces, primary first (empty when no listed file exists).</returns>
    public static List<FontFaceSource> LoadFaces(LocaleInfo locale, string fontsDirectory) =>
        LoadFaces(locale, GameFontRole.Ui, fontsDirectory);

    /// <summary>
    /// Builds the ordered face stack of <paramref name="locale"/> for <paramref name="role"/> from <paramref name="fontsDirectory"/>.
    /// Missing files are skipped.
    /// </summary>
    public static List<FontFaceSource> LoadFaces(LocaleInfo locale, GameFontRole role, string fontsDirectory) =>
        LoadFacesCore(locale, role, fontsDirectory, fileBytesCache: null);

    private static List<FontFaceSource> LoadFacesCore(
        LocaleInfo locale,
        GameFontRole role,
        string fontsDirectory,
        Dictionary<string, byte[]>? fileBytesCache)
    {
        ArgumentNullException.ThrowIfNull(locale);
        ArgumentException.ThrowIfNullOrEmpty(fontsDirectory, nameof(fontsDirectory));
        List<LocaleFontFace> stack = ResolveRoleStack(locale, role);
        List<FontFaceSource> faces = new(stack.Count);
        for (int i = 0; i < stack.Count; i++)
        {
            LocaleFontFace face = stack[i];
            string path = Path.Combine(fontsDirectory, face.File);
            byte[]? ttfBytes = ReadFontBytesCached(path, fileBytesCache);
            if (ttfBytes is not null)
            {
                faces.Add(new FontFaceSource(face.File, ttfBytes, face.PixelSize));
            }
        }

        return faces;
    }

    private static byte[]? ReadFontBytesCached(string path, Dictionary<string, byte[]>? cache)
    {
        if (cache is not null && cache.TryGetValue(path, out byte[]? cached))
        {
            return cached;
        }

        if (!File.Exists(path))
        {
            return null;
        }

        byte[] bytes = File.ReadAllBytes(path);
        cache?.Add(path, bytes);
        return bytes;
    }

    /// <summary>
    /// Loads a <see cref="BitmapFont"/> for a specific <see cref="GameFontRole"/> baked at <paramref name="uiScale"/>.
    /// </summary>
    public static BitmapFont LoadFont(IGraphicsDevice device, LocaleInfo? locale, GameFontRole role, float uiScale) =>
        LoadFontCore(device, locale, role, uiScale, fileBytesCache: null);

    private static BitmapFont LoadFontCore(
        IGraphicsDevice device,
        LocaleInfo? locale,
        GameFontRole role,
        float uiScale,
        Dictionary<string, byte[]>? fileBytesCache)
    {
        ArgumentNullException.ThrowIfNull(device);

        LocaleInfo active = locale ?? GameText.Current.Locale;
        string? fontsDir = TryFindFontsDirectory();
        if (fontsDir is not null)
        {
            List<FontFaceSource> faces = LoadFacesCore(active, role, fontsDir, fileBytesCache);
            if (faces.Count > 0)
            {
                return TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:{role}", device, faces, UnicodeGlyphRanges.LatinFull, uiScale);
            }

            if (role != GameFontRole.Ui)
            {
                List<FontFaceSource> uiFaces = LoadFacesCore(active, GameFontRole.Ui, fontsDir, fileBytesCache);
                if (uiFaces.Count > 0)
                {
                    return TrueTypeFontLoader.CreateFromTrueType(active.Code, device, uiFaces, UnicodeGlyphRanges.LatinFull, uiScale);
                }
            }

            string? anyFont = TryFindFontPath();
            if (anyFont is not null)
            {
                string fallbackName = Path.GetFileNameWithoutExtension(anyFont);
                byte[] fallbackBytes = ReadFontBytesCached(anyFont, fileBytesCache) ?? File.ReadAllBytes(anyFont);
                FontFaceSource[] fallback = [new FontFaceSource(fallbackName, fallbackBytes, 16f)];
                return TrueTypeFontLoader.CreateFromTrueType(fallbackName, device, fallback, UnicodeGlyphRanges.Ascii, uiScale);
            }
        }

        return CreateEmbeddedFallback(device);
    }

    /// <summary>
    /// Loads all 4 curated semantic font roles (<see cref="GameFontSet"/>) baked for <paramref name="uiScale"/>,
    /// reusing identical role stacks to avoid duplicate atlases.
    /// </summary>
    public static GameFontSet LoadFontSet(IGraphicsDevice device, LocaleInfo? locale, float uiScale)
    {
        ArgumentNullException.ThrowIfNull(device);

        LocaleInfo active = locale ?? GameText.Current.Locale;
        // Cache each .ttf payload only for the duration of this LoadFontSet call so overlapping stacks read disk once.
        Dictionary<string, byte[]> fileBytesCache = new(StringComparer.OrdinalIgnoreCase);
        BitmapFont? ownedUi = null;
        BitmapFont? ownedDisplay = null;
        BitmapFont? ownedArcane = null;
        BitmapFont? ownedNumeric = null;
        BitmapFont? ownedTitle = null;
        BitmapFont? ownedCaption = null;
        BitmapFont? ownedNumericCaption = null;
        try
        {
            ownedUi = LoadFontCore(device, active, GameFontRole.Ui, uiScale, fileBytesCache);
            BitmapFont display = StacksEqual(active.DisplayFonts, active.Fonts)
                ? ownedUi
                : (ownedDisplay = LoadFontCore(device, active, GameFontRole.Display, uiScale, fileBytesCache));
            BitmapFont arcane = StacksEqual(active.ArcaneFonts, active.Fonts)
                ? ownedUi
                : (ownedArcane = LoadFontCore(device, active, GameFontRole.Arcane, uiScale, fileBytesCache));
            BitmapFont numeric = StacksEqual(active.NumericFonts, active.Fonts)
                ? ownedUi
                : (ownedNumeric = LoadFontCore(device, active, GameFontRole.Numeric, uiScale, fileBytesCache));

            BitmapFont displayTitle = LoadDisplayTitleFont(device, active, uiScale, fileBytesCache) ?? display;
            if (!ReferenceEquals(displayTitle, display))
            {
                ownedTitle = displayTitle;
            }

            BitmapFont caption = (ownedCaption = LoadCaptionFont(device, active, GameFontRole.Ui, uiScale, fileBytesCache)) ?? ownedUi;
            BitmapFont numericCaption = StacksEqual(active.NumericFonts, active.Fonts)
                ? caption
                : (ownedNumericCaption = LoadCaptionFont(device, active, GameFontRole.Numeric, uiScale, fileBytesCache)) ?? numeric;

            GameFontSet result = new(ownedUi, display, arcane, numeric, displayTitle, caption, numericCaption);
            ownedUi = null;
            ownedDisplay = null;
            ownedArcane = null;
            ownedNumeric = null;
            ownedTitle = null;
            ownedCaption = null;
            ownedNumericCaption = null;
            return result;
        }
        finally
        {
            ownedNumericCaption?.Dispose();
            ownedCaption?.Dispose();
            ownedTitle?.Dispose();
            ownedNumeric?.Dispose();
            ownedArcane?.Dispose();
            ownedDisplay?.Dispose();
            ownedUi?.Dispose();
        }
    }

    /// <summary>
    /// Bakes <paramref name="role"/>'s stack at the caption pixel size (<see cref="UiMetrics.CaptionScale"/> of its
    /// configured size), so captions drawn at scale 1 are rasterized for their own size rather than minified.
    /// </summary>
    private static BitmapFont? LoadCaptionFont(
        IGraphicsDevice device,
        LocaleInfo active,
        GameFontRole role,
        float uiScale,
        Dictionary<string, byte[]> fileBytesCache)
    {
        string? fontsDir = TryFindFontsDirectory();
        if (fontsDir is null)
        {
            return null;
        }

        List<FontFaceSource> faces = LoadFacesCore(active, role, fontsDir, fileBytesCache);
        if (faces.Count == 0)
        {
            return null;
        }

        for (int i = 0; i < faces.Count; i++)
        {
            FontFaceSource face = faces[i];
            faces[i] = new FontFaceSource(face.Name, face.Data, MathF.Round(face.PixelSize * UiMetrics.CaptionScale));
        }

        return TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:{role}:caption", device, faces, UnicodeGlyphRanges.LatinFull, uiScale);
    }

    private static BitmapFont? LoadDisplayTitleFont(
        IGraphicsDevice device,
        LocaleInfo active,
        float uiScale,
        Dictionary<string, byte[]> fileBytesCache)
    {
        string? fontsDir = TryFindFontsDirectory();
        if (fontsDir is null)
        {
            return null;
        }

        List<FontFaceSource> faces = LoadFacesCore(active, GameFontRole.Display, fontsDir, fileBytesCache);
        if (faces.Count == 0)
        {
            faces = LoadFacesCore(active, GameFontRole.Ui, fontsDir, fileBytesCache);
        }

        return faces.Count > 0
            ? TrueTypeFontLoader.CreateFromTrueType($"{active.Code}:display_title", device, faces, UnicodeGlyphRanges.Ascii, uiScale * 3f)
            : null;
    }

    /// <summary>
    /// Loads the game UI <see cref="BitmapFont"/> for the active locale and shared 1x1 white pixel texture on <paramref name="device"/>.
    /// </summary>
    /// <param name="device">Active OpenGL graphics device.</param>
    /// <returns>The ready-to-render UI font and white pixel texture.</returns>
    public static (BitmapFont Font, Texture2D WhitePixel) Load(IGraphicsDevice device) => Load(device, uiScale: 1f);

    /// <summary>
    /// Loads the game UI <see cref="BitmapFont"/> baked for <paramref name="uiScale"/> (see
    /// <see cref="LoadFont(IGraphicsDevice, LocaleInfo?, GameFontRole, float)"/>) and the shared 1x1 white pixel texture.
    /// </summary>
    /// <param name="device">Active OpenGL graphics device.</param>
    /// <param name="uiScale">Screen pixels per layout unit.</param>
    /// <returns>The ready-to-render UI font and white pixel texture.</returns>
    public static (BitmapFont Font, Texture2D WhitePixel) Load(IGraphicsDevice device, float uiScale)
    {
        (GameFontSet fontSet, Texture2D whitePixel) = LoadSet(device, uiScale);
        BitmapFont ui = fontSet.Ui;
        if (!ReferenceEquals(fontSet.Display, ui))
        {
            fontSet.Display.Dispose();
        }

        if (!ReferenceEquals(fontSet.Arcane, ui) && !ReferenceEquals(fontSet.Arcane, fontSet.Display))
        {
            fontSet.Arcane.Dispose();
        }

        if (!ReferenceEquals(fontSet.Numeric, ui) && !ReferenceEquals(fontSet.Numeric, fontSet.Display) && !ReferenceEquals(fontSet.Numeric, fontSet.Arcane))
        {
            fontSet.Numeric.Dispose();
        }

        return (ui, whitePixel);
    }

    /// <summary>
    /// Loads the full <see cref="GameFontSet"/> baked at <paramref name="uiScale"/> and shared 1x1 white pixel texture.
    /// </summary>
    public static (GameFontSet FontSet, Texture2D WhitePixel) LoadSet(IGraphicsDevice device, float uiScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(device);

        Texture2D? whitePixel = null;
        GameFontSet? fontSet = null;

        try
        {
            whitePixel = new Texture2D(
                device.Gl,
                device.StateCache,
                1,
                1,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);
            ReadOnlySpan<byte> white = [255, 255, 255, 255];
            whitePixel.SetData(white);

            fontSet = LoadFontSet(device, locale: null, uiScale);

            GameFontSet resultSet = fontSet;
            Texture2D resultWhite = whitePixel;
            fontSet = null;
            whitePixel = null;
            return (resultSet, resultWhite);
        }
        finally
        {
            fontSet?.Dispose();
            whitePixel?.Dispose();
        }
    }

    private static List<LocaleFontFace> ResolveRoleStack(LocaleInfo locale, GameFontRole role) => role switch
    {
        GameFontRole.Display when locale.DisplayFonts.Count > 0 => locale.DisplayFonts,
        GameFontRole.Arcane when locale.ArcaneFonts.Count > 0 => locale.ArcaneFonts,
        GameFontRole.Numeric when locale.NumericFonts.Count > 0 => locale.NumericFonts,
        GameFontRole.Ui or GameFontRole.Display or GameFontRole.Arcane or GameFontRole.Numeric or _ => locale.Fonts,
    };

    private static bool StacksEqual(List<LocaleFontFace> a, List<LocaleFontFace> b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a.Count == 0 || a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i].File, b[i].File, StringComparison.Ordinal) || a[i].PixelSize != b[i].PixelSize)
            {
                return false;
            }
        }

        return true;
    }

    private static BitmapFont CreateEmbeddedFallback(IGraphicsDevice device)
    {
        byte[] pixels = new byte[FallbackAtlasWidth * FallbackAtlasHeight * 4];
        Texture2D? atlasTex = null;

        try
        {
            atlasTex = new Texture2D(
                device.Gl,
                device.StateCache,
                FallbackAtlasWidth,
                FallbackAtlasHeight,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);

            for (int code = 32; code <= 126; code++)
            {
                int glyphIdx = code - 32;
                int col = glyphIdx % Columns;
                int row = glyphIdx / Columns;
                int cellX = col * CellSize;
                int cellY = row * CellSize;

                uint[] rows = GetGlyphRows((char)code);
                for (int r = 0; r < 7; r++)
                {
                    uint bits = rows[r];
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1U << (4 - c))) == 0)
                        {
                            continue;
                        }

                        int px = cellX + c;
                        int py = cellY + r;
                        int byteIdx = ((py * FallbackAtlasWidth) + px) * 4;
                        pixels[byteIdx] = 255;
                        pixels[byteIdx + 1] = 255;
                        pixels[byteIdx + 2] = 255;
                        pixels[byteIdx + 3] = 255;
                    }
                }
            }

            atlasTex.SetData(pixels);
            BitmapFontAtlas atlas = new(atlasTex);
            atlasTex = null;

            for (int code = 32; code <= 126; code++)
            {
                int glyphIdx = code - 32;
                int col = glyphIdx % Columns;
                int row = glyphIdx / Columns;
                RectangleF rect = new(col * CellSize, row * CellSize, 5f, 7f);
                atlas.AddGlyph(new FontGlyph(code, in rect, 0f, 1f, 6f));
            }

            FontMetrics metrics = new(fontSize: 8f, lineHeight: 10f, baseLine: 7f, spaceWidth: 5f, tabWidth: 20f);
            return new BitmapFont("CarbonPixelFallback", atlas, in metrics);
        }
        finally
        {
            atlasTex?.Dispose();
        }
    }

    private static uint[] GetGlyphRows(char ch)
    {
        if (s_glyphs.TryGetValue(ch, out uint[]? rows))
        {
            return rows;
        }

        char upper = char.ToUpperInvariant(ch);
        return s_glyphs.TryGetValue(upper, out uint[]? upperRows) ? upperRows : s_glyphs[' '];
    }

    private static readonly FrozenDictionary<char, uint[]> s_glyphs = new Dictionary<char, uint[]>
    {
        [' '] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00],
        ['!'] = [0x04, 0x04, 0x04, 0x04, 0x00, 0x04, 0x00],
        ['"'] = [0x0A, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00],
        ['#'] = [0x0A, 0x1F, 0x0A, 0x0A, 0x1F, 0x0A, 0x00],
        ['$'] = [0x04, 0x0F, 0x14, 0x0E, 0x05, 0x1E, 0x04],
        ['%'] = [0x18, 0x19, 0x02, 0x04, 0x08, 0x13, 0x03],
        ['&'] = [0x0C, 0x12, 0x14, 0x08, 0x15, 0x12, 0x0D],
        ['\''] = [0x04, 0x04, 0x08, 0x00, 0x00, 0x00, 0x00],
        ['('] = [0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02],
        [')'] = [0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08],
        ['*'] = [0x00, 0x04, 0x15, 0x0E, 0x15, 0x04, 0x00],
        ['+'] = [0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00],
        [','] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x04, 0x08],
        ['-'] = [0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00],
        ['.'] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x04, 0x00],
        ['/'] = [0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10],
        ['0'] = [0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E],
        ['1'] = [0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['2'] = [0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F],
        ['3'] = [0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E],
        ['4'] = [0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02],
        ['5'] = [0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E],
        ['6'] = [0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E],
        ['7'] = [0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08],
        ['8'] = [0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E],
        ['9'] = [0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C],
        [':'] = [0x00, 0x04, 0x00, 0x00, 0x04, 0x00, 0x00],
        ['<'] = [0x02, 0x04, 0x08, 0x10, 0x08, 0x04, 0x02],
        ['='] = [0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00],
        ['>'] = [0x08, 0x04, 0x02, 0x01, 0x02, 0x04, 0x08],
        ['?'] = [0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04],
        ['@'] = [0x0E, 0x11, 0x17, 0x15, 0x17, 0x10, 0x0E],
        ['['] = [0x0E, 0x08, 0x08, 0x08, 0x08, 0x08, 0x0E],
        ['\\'] = [0x10, 0x08, 0x08, 0x04, 0x02, 0x02, 0x01],
        [']'] = [0x0E, 0x02, 0x02, 0x02, 0x02, 0x02, 0x0E],
        ['_'] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F],
        ['|'] = [0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04],
        ['A'] = [0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11],
        ['B'] = [0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E],
        ['C'] = [0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E],
        ['D'] = [0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C],
        ['E'] = [0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F],
        ['F'] = [0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10],
        ['G'] = [0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F],
        ['H'] = [0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11],
        ['I'] = [0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['J'] = [0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C],
        ['K'] = [0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11],
        ['L'] = [0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F],
        ['M'] = [0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11],
        ['N'] = [0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11],
        ['O'] = [0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['P'] = [0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10],
        ['Q'] = [0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D],
        ['R'] = [0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11],
        ['S'] = [0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E],
        ['T'] = [0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04],
        ['U'] = [0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['V'] = [0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04],
        ['W'] = [0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11],
        ['X'] = [0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11],
        ['Y'] = [0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04],
        ['Z'] = [0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F],
        ['a'] = [0x00, 0x00, 0x0E, 0x01, 0x0F, 0x11, 0x0F],
        ['b'] = [0x10, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x1E],
        ['c'] = [0x00, 0x00, 0x0E, 0x11, 0x10, 0x11, 0x0E],
        ['d'] = [0x01, 0x01, 0x0F, 0x11, 0x11, 0x11, 0x0F],
        ['e'] = [0x00, 0x00, 0x0E, 0x11, 0x1F, 0x10, 0x0E],
        ['f'] = [0x06, 0x08, 0x1E, 0x08, 0x08, 0x08, 0x08],
        ['g'] = [0x00, 0x0F, 0x11, 0x11, 0x0F, 0x01, 0x0E],
        ['h'] = [0x10, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x11],
        ['i'] = [0x04, 0x00, 0x0C, 0x04, 0x04, 0x04, 0x0E],
        ['j'] = [0x02, 0x00, 0x06, 0x02, 0x02, 0x12, 0x0C],
        ['k'] = [0x10, 0x10, 0x12, 0x14, 0x18, 0x14, 0x12],
        ['l'] = [0x0C, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['m'] = [0x00, 0x00, 0x1A, 0x15, 0x15, 0x11, 0x11],
        ['n'] = [0x00, 0x00, 0x1E, 0x11, 0x11, 0x11, 0x11],
        ['o'] = [0x00, 0x00, 0x0E, 0x11, 0x11, 0x11, 0x0E],
        ['p'] = [0x00, 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10],
        ['q'] = [0x00, 0x0F, 0x11, 0x11, 0x0F, 0x01, 0x01],
        ['r'] = [0x00, 0x00, 0x16, 0x19, 0x10, 0x10, 0x10],
        ['s'] = [0x00, 0x0F, 0x10, 0x0E, 0x01, 0x1E, 0x00],
        ['t'] = [0x08, 0x08, 0x1E, 0x08, 0x08, 0x09, 0x06],
        ['u'] = [0x00, 0x00, 0x11, 0x11, 0x11, 0x11, 0x0F],
        ['v'] = [0x00, 0x00, 0x11, 0x11, 0x11, 0x0A, 0x04],
        ['w'] = [0x00, 0x00, 0x11, 0x11, 0x15, 0x15, 0x0A],
        ['x'] = [0x00, 0x00, 0x11, 0x0A, 0x04, 0x0A, 0x11],
        ['y'] = [0x00, 0x11, 0x11, 0x0F, 0x01, 0x12, 0x0C],
        ['z'] = [0x00, 0x00, 0x1F, 0x02, 0x04, 0x08, 0x1F],
    }.ToFrozenDictionary();
}
