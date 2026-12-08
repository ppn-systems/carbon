// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Strategy interface for executing one compiled mod script action step (ADR-069).
/// </summary>
internal interface IModScriptActionExecutor
{
    void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context);
}
