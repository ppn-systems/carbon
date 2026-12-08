// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Compiled declarative mod script rule ready for bounded execution in <see cref="ModScriptRuntime"/> (ADR-069).
/// </summary>
internal sealed record CompiledModScriptRule(
    string ModId,
    ModScriptEventKind Event,
    string Command,
    string Description,
    string RequiredPermission,
    bool HasCondition,
    CompiledModScriptCondition Condition,
    CompiledModScriptAction[] Actions);
