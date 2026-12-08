// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Port for executing compiled declarative community mod scripts deterministically across server hooks and slash
/// commands (ADR-069).
/// </summary>
public interface IModScriptRuntime
{
    /// <summary>Gets total compiled rules across all loaded mods.</summary>
    int RuleCount { get; }

    /// <summary>Gets slash commands declared by loaded mods.</summary>
    IReadOnlyList<ModScriptCommandRegistration> RegisteredCommands { get; }

    /// <summary>Executes all matching non-command rules for <paramref name="eventKind"/>.</summary>
    int ExecuteEvent(
        ModScriptEventKind eventKind,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng);

    /// <summary>Executes matching <c>on_command</c> rules for <paramref name="commandName"/>.</summary>
    bool TryExecuteCommand(
        string commandName,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng,
        out int stepsExecuted);
}
