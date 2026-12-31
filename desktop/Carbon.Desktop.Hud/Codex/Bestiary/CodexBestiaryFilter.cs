// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>Filter chip for the Bestiary monster list (ADR-079).</summary>
public enum CodexBestiaryFilter : byte
{
    /// <summary>All 45 monster archetypes.</summary>
    All = 0,

    /// <summary>Surface / overworld monsters.</summary>
    Overworld = 1,

    /// <summary>Subterranean cavern monsters.</summary>
    Cavern = 2,

    /// <summary>Boss monsters.</summary>
    Bosses = 3,
}
