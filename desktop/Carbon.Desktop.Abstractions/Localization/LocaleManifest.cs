// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Configuration.Ini;
using Carbon.Desktop.Abstractions.Localization.Text;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// <c>resources/localization/locales.ini</c>: the selectable locales and their font stacks (ADR-023 D1, D5).
/// </summary>
/// <remarks>
/// <code>
/// [general]
/// default = en
/// wordmark = cinzel_bold.ttf@16
///
/// [locale.vi]
/// name = Tiếng Việt
/// group = .
/// decimal = ,
/// date = dd/MM/yyyy
/// fonts = vt323.ttf@20
/// </code>
/// <c>fonts</c> is a comma-separated, primary-first list of <c>file@pixelSize</c> under <c>resources/fonts</c>.
/// <c>wordmark</c> is the one face of the game's name; it belongs to no language, so no locale section may name it.
/// </remarks>
public sealed class LocaleManifest
{
    private const string LocaleSectionPrefix = "locale.";
    private const string GeneralSection = "general";
    private const string WordmarkKey = "wordmark";

    /// <summary>Gets or sets the default locale code.</summary>
    public string DefaultLocale { get; set; } = "en";

    /// <summary>
    /// Gets or sets the face of the game's name, the same in every language. A manifest read from a file always has one;
    /// <see langword="null"/> only in the built-in manifest of a client without its resources.
    /// </summary>
    public LocaleFontFace? Wordmark { get; set; }

    /// <summary>Gets or sets the selectable locales in display order.</summary>
    public List<LocaleInfo> Locales { get; set; } = [];

    /// <summary>Builds the manifest from a parsed <c>locales.ini</c>.</summary>
    /// <param name="document">The parsed document.</param>
    /// <param name="sourceName">Label used in error messages.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="IniFormatException">The wordmark is missing, a locale section is incomplete or names the wordmark, or a font entry is malformed.</exception>
    public static LocaleManifest FromIni(IniDocument document, string sourceName = "locales.ini")
    {
        ArgumentNullException.ThrowIfNull(document);
        LocaleManifest manifest = new();
        if (document.TryGetValue("general.default", out string defaultLocale) && defaultLocale.Length > 0)
        {
            manifest.DefaultLocale = defaultLocale;
        }

        manifest.Wordmark = ParseWordmark(document, sourceName);

        foreach (string section in document.Sections)
        {
            if (!section.StartsWith(LocaleSectionPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            LocaleInfo locale = new() { Code = section[LocaleSectionPrefix.Length..] };
            char? group = null;
            char? decimalMark = null;
            string date = string.Empty;
            foreach (IniEntry entry in document.InSection(section))
            {
                switch (entry.Key)
                {
                    case "group":
                        group = ParseMark(entry, sourceName);
                        break;
                    case "decimal":
                        decimalMark = ParseMark(entry, sourceName);
                        break;
                    case "date":
                        date = entry.Value;
                        break;
                    case "name":
                        locale.NativeName = entry.Value;
                        break;
                    case "fonts":
                        locale.Fonts = ParseFonts(entry, sourceName);
                        break;
                    case "fonts.display":
                        locale.DisplayFonts = ParseFonts(entry, sourceName);
                        break;
                    case "fonts.arcane":
                        locale.ArcaneFonts = ParseFonts(entry, sourceName);
                        break;
                    case "fonts.numeric":
                        locale.NumericFonts = ParseFonts(entry, sourceName);
                        break;
                    case WordmarkKey:
                    case "fonts.wordmark":
                        throw new IniFormatException(sourceName, entry.Line, $"[{section}] cannot name '{entry.Key}': the game's name has one face in every language, set '{WordmarkKey}' in [{GeneralSection}]");
                    default:
                        throw new IniFormatException(sourceName, entry.Line, $"unknown locale setting '{entry.Key}' (expected name, group, decimal, date, fonts, fonts.display, fonts.arcane, fonts.numeric)");
                }
            }

            if (locale.NativeName.Length == 0 || locale.Fonts.Count == 0)
            {
                throw new IniFormatException(sourceName, 0, $"[{section}] needs both 'name' and 'fonts'");
            }

            if (group is not { } groupMark || decimalMark is not { } point)
            {
                throw new IniFormatException(sourceName, 0, $"[{section}] needs 'group' and 'decimal'");
            }

            if (date.Length == 0)
            {
                throw new IniFormatException(sourceName, 0, $"[{section}] needs 'date'");
            }

            locale.DateFormat = date;

            try
            {
                locale.Numbers = new NumberText(groupMark, point);
            }
            catch (ArgumentException ex)
            {
                throw new IniFormatException(sourceName, 0, $"[{section}] {ex.Message}");
            }

            if (locale.DisplayFonts.Count == 0)
            {
                locale.DisplayFonts = [.. locale.Fonts];
            }

            if (locale.ArcaneFonts.Count == 0)
            {
                locale.ArcaneFonts = [.. locale.Fonts];
            }

            if (locale.NumericFonts.Count == 0)
            {
                locale.NumericFonts = [.. locale.Fonts];
            }

            manifest.Locales.Add(locale);
        }

        return manifest;
    }

    private static char ParseMark(IniEntry entry, string sourceName) =>
        entry.Value.Length == 1
            ? entry.Value[0]
            : throw new IniFormatException(sourceName, entry.Line, $"'{entry.Key}' takes one mark, not '{entry.Value}'");

    private static LocaleFontFace ParseWordmark(IniDocument document, string sourceName)
    {
        foreach (IniEntry entry in document.InSection(GeneralSection))
        {
            if (entry.Key == WordmarkKey)
            {
                List<LocaleFontFace> faces = ParseFonts(entry, sourceName);
                return faces.Count == 1
                    ? faces[0]
                    : throw new IniFormatException(sourceName, entry.Line, $"'{WordmarkKey}' takes exactly one 'file@pixelSize'");
            }
        }

        throw new IniFormatException(sourceName, 0, $"[{GeneralSection}] needs '{WordmarkKey} = file@pixelSize', the face of the game's name");
    }

    private static List<LocaleFontFace> ParseFonts(IniEntry entry, string sourceName)
    {
        List<LocaleFontFace> fonts = [];
        foreach (string part in entry.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int at = part.LastIndexOf('@');
            if (at <= 0 || !float.TryParse(part[(at + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out float size) || size <= 0f)
            {
                throw new IniFormatException(sourceName, entry.Line, $"font '{part}' must be 'file@pixelSize'");
            }

            fonts.Add(new LocaleFontFace { File = part[..at].Trim(), PixelSize = size });
        }

        return fonts;
    }
}
