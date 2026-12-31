// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>What the character has discovered.</summary>
public interface ICodexSession
{
    /// <summary>Gets the codex as the server last described it.</summary>
    CodexView View { get; }
}
