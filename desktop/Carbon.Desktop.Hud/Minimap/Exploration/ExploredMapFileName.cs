// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Minimap.Exploration;

/// <summary>Names the file that holds the explored map of one world, seed, character and place.</summary>
internal static class ExploredMapFileName
{
    private const int MaxPartLength = 32;
    private const int MaxPlaceLength = 96;

    /// <summary>
    /// Gets the file name. The generator version is part of it: a new generator lays out a different world, so a map
    /// explored in the old one must not be drawn over it. An empty <paramref name="place"/> adds nothing.
    /// </summary>
    public static string Of(string worldId, ulong seed, string character, string place)
    {
        string at = place.Length == 0 ? string.Empty : "@" + EncodePlace(place);
        return $"{SafePart(worldId)}_{seed.ToString("x16", CultureInfo.InvariantCulture)}_g{ProceduralWorldGenerator.GeneratorVersion}_{SafePart(character)}{at}.cmap";
    }

    private static string SafePart(string value)
    {
        Span<char> buffer = stackalloc char[Math.Min(value.Length, MaxPartLength)];
        for (int i = 0; i < buffer.Length; i++)
        {
            char c = value[i];
            buffer[i] = char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_';
        }

        return buffer.IsEmpty ? "default" : new string(buffer);
    }

    // Lower-case letters, digits and '-' stay; every other byte is written _xx. So two places never share a name, also
    // where the file system ignores case. A name too long for a file keeps its start and a hash of the whole.
    private static string EncodePlace(string place)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(place);
        StringBuilder name = new(bytes.Length);
        foreach (byte b in bytes)
        {
            char c = (char)b;
            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
            {
                _ = name.Append(c);
            }
            else
            {
                _ = name.Append(CultureInfo.InvariantCulture, $"_{b:x2}");
            }
        }

        return name.Length <= MaxPlaceLength
            ? name.ToString()
            : $"{name.ToString(0, 64)}_{Convert.ToHexStringLower(SHA256.HashData(bytes).AsSpan(0, 16))}";
    }
}
