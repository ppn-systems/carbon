// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Codex;

/// <summary>
/// Client-side command port for the Codex (ADR-079).
/// </summary>
public interface ICodexSession
{
    /// <summary>Requests a full Codex snapshot from the server.</summary>
    bool TryQuery();
}
