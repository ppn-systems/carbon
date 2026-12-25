// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>A slash command registered by one mod's <c>on_command</c> rules (ADR-069).</summary>
/// <param name="ModId">The mod the command belongs to.</param>
/// <param name="Command">The command word, without the slash.</param>
/// <param name="Description">The first description its rules give.</param>
/// <param name="RequiredPermissions">
/// What each of its rules asks for, each once, in rule order; empty for a rule that asks for nothing.
/// </param>
public sealed record ScriptCommandDefinition(
    string ModId,
    string Command,
    string Description,
    IReadOnlyList<string> RequiredPermissions);
