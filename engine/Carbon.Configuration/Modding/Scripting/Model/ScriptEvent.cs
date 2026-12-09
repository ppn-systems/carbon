// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>
/// Event payload passed to <see cref="ScriptRuntime"/> when evaluating sandboxed mod script rules (ADR-069).
/// </summary>
public readonly record struct ScriptEvent(
    string WorldId,
    bool IsNight,
    bool IsBloodMoon,
    ulong PlayerConnectionId = 0UL,
    string PlayerName = "",
    int PlayerLevel = 0,
    string MonsterId = "",
    string CommandName = "",
    IReadOnlyList<string>? CommandArgs = null);
