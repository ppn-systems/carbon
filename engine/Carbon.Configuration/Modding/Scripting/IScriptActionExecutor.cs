// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Strategy interface for executing one compiled mod script action step (ADR-069).
/// </summary>
internal interface IScriptActionExecutor
{
    void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context);
}
