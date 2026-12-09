// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>Compiled slash command entry registered by a mod script (ADR-069).</summary>
public readonly record struct ScriptCommandDefinition(
    string ModId,
    string Command,
    string Description,
    string RequiredPermission);
