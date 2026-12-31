// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>The text keys of the atlas biomes, built once so no frame builds them.</summary>
internal static class CodexBiomeNames
{
    public const int Count = 16;

    private static readonly string[] s_keys = Build();

    public static string Key(BiomeKind biome) => s_keys[Math.Clamp((int)biome, 0, Count - 1)];

    private static string[] Build()
    {
        string[] keys = new string[Count];
        for (int i = 0; i < Count; i++)
        {
            keys[i] = GameText.BiomeKey((BiomeKind)i);
        }

        return keys;
    }
}
