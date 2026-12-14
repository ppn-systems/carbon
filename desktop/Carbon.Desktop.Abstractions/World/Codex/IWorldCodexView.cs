// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Codex;

/// <summary>
/// Read-only query port for the character Codex &amp; Cosmetic Wardrobe (ADR-079).
/// </summary>
public interface IWorldCodexView
{
    /// <summary>Gets the latest cached Codex &amp; Cosmetic Wardrobe snapshot.</summary>
    CodexView Codex => CodexView.Empty;
}
