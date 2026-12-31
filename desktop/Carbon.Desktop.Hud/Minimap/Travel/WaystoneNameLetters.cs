// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Characters;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>The letters a waystone name may hold (ADR-126 D8); the server checks again.</summary>
public static class WaystoneNameLetters
{
    /// <summary>Takes a typed letter as a waystone name stores it.</summary>
    public static bool Accept(char typed, out char accepted)
    {
        accepted = CharacterNameRules.NormalizeInputChar(typed);
        return CharacterNameRules.IsAllowedChar(accepted);
    }
}
