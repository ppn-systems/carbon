// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Localization;
using Carbon.Graphics.Fonts.TrueType;

namespace Carbon.App.Ui.Fonts;

/// <summary>
/// The font files of the game: the <c>resources/fonts</c> folder and the faces a language names for a role
/// (<c>resources/localization/locales.json</c>, ADR-023 D5). One instance serves one load and reads each file once, so
/// that stacks that share a face share its bytes.
/// </summary>
public sealed class GameFontFiles
{
    private const string PreferredFile = "inter_medium.ttf";

    private readonly string _directory;
    private readonly Dictionary<string, byte[]> _bytes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new instance of the <see cref="GameFontFiles"/> class over <paramref name="directory"/>.</summary>
    public GameFontFiles(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        _directory = directory;
    }

    /// <summary>Searches the standard runtime directories for a <c>resources/fonts</c> that holds a font.</summary>
    /// <returns>The folder, or <see langword="null"/> when there is none.</returns>
    public static string? TryFindDirectory() => TryFindDirectory(ResourcePathLocator.Machine());

    /// <summary>Searches <paramref name="resources"/> for a <c>resources/fonts</c> that holds a font.</summary>
    /// <returns>The folder, or <see langword="null"/> when there is none.</returns>
    public static string? TryFindDirectory(ResourceRoots resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        return resources.TryFind(
            static candidate => Directory.Exists(candidate) && Directory.GetFiles(candidate, "*.ttf").Length > 0 ? candidate : null,
            "fonts");
    }

    /// <summary>Gets the faces <paramref name="locale"/> names for <paramref name="role"/>; a role it says nothing of takes the UI's.</summary>
    public static List<LocaleFontFace> Stack(LocaleInfo locale, GameFontRole role)
    {
        ArgumentNullException.ThrowIfNull(locale);
        return role switch
        {
            GameFontRole.Display when locale.DisplayFonts.Count > 0 => locale.DisplayFonts,
            GameFontRole.Arcane when locale.ArcaneFonts.Count > 0 => locale.ArcaneFonts,
            GameFontRole.Numeric when locale.NumericFonts.Count > 0 => locale.NumericFonts,
            GameFontRole.Ui or GameFontRole.Display or GameFontRole.Arcane or GameFontRole.Numeric or _ => locale.Fonts,
        };
    }

    /// <summary>Gets the face stack of <paramref name="locale"/> for <paramref name="role"/>, primary first. Missing files are skipped.</summary>
    public List<FontFaceSource> Faces(LocaleInfo locale, GameFontRole role = GameFontRole.Ui)
    {
        List<LocaleFontFace> stack = Stack(locale, role);
        List<FontFaceSource> faces = new(stack.Count);
        for (int i = 0; i < stack.Count; i++)
        {
            if (this.Face(stack[i]) is { } face)
            {
                faces.Add(face);
            }
        }

        return faces;
    }

    /// <summary>Gets one face, or <see langword="null"/> when its file is not there.</summary>
    public FontFaceSource? Face(LocaleFontFace face)
    {
        ArgumentNullException.ThrowIfNull(face);
        return this.Read(face.File) is { } data ? new FontFaceSource(face.File, data, face.PixelSize) : null;
    }

    /// <summary>Gets a face of any font of the folder, the usual UI font first, for a language whose own are all missing.</summary>
    public FontFaceSource? AnyFace(float pixelSize)
    {
        string file = PreferredFile;
        if (!File.Exists(Path.Combine(_directory, file)))
        {
            string[] fonts = Directory.GetFiles(_directory, "*.ttf");
            if (fonts.Length == 0)
            {
                return null;
            }

            file = Path.GetFileName(fonts[0]);
        }

        return this.Read(file) is { } data ? new FontFaceSource(Path.GetFileNameWithoutExtension(file), data, pixelSize) : null;
    }

    private byte[]? Read(string file)
    {
        string path = Path.Combine(_directory, file);
        if (_bytes.TryGetValue(path, out byte[]? cached))
        {
            return cached;
        }

        if (!File.Exists(path))
        {
            return null;
        }

        byte[] bytes = File.ReadAllBytes(path);
        _bytes.Add(path, bytes);
        return bytes;
    }
}
