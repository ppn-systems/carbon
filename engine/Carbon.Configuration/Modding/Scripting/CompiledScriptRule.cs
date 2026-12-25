// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Modding.Scripting.Model;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Compiled declarative mod script rule ready for bounded execution in <see cref="ScriptRuntime"/> (ADR-069).
/// </summary>
internal sealed record CompiledScriptRule(
    string ModId,
    ScriptEventKind Event,
    string Command,
    string Description,
    string RequiredPermission,
    bool HasCondition,
    CompiledScriptCondition Condition,
    CompiledScriptAction[] Actions,
    string Source);
