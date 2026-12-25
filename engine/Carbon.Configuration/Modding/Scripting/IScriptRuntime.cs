// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Port for executing compiled declarative community mod scripts deterministically across server hooks and slash
/// commands (ADR-069).
/// </summary>
public interface IScriptRuntime
{
    /// <summary>Gets total compiled rules across all loaded mods.</summary>
    int RuleCount { get; }

    /// <summary>Gets slash commands declared by loaded mods.</summary>
    IReadOnlyList<ScriptCommandDefinition> RegisteredCommands { get; }

    /// <summary>Executes all matching non-command rules for <paramref name="eventKind"/>.</summary>
    int ExecuteEvent(
        ScriptEventKind eventKind,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng);

    /// <summary>
    /// Executes the <c>on_command</c> rules of <paramref name="commandName"/> that <paramref name="mayRun"/> allows;
    /// it is asked for each rule with the permission that rule requires.
    /// </summary>
    ScriptCommandStatus ExecuteCommand(
        string commandName,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng,
        Func<string, bool> mayRun);
}
