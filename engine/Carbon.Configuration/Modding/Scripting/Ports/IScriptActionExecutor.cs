// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Modding.Scripting.Model;

namespace Carbon.Configuration.Modding.Scripting.Ports;

/// <summary>
/// Strategy interface for executing one compiled mod script action step (ADR-069).
/// </summary>
internal interface IScriptActionExecutor
{
    void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context);
}
