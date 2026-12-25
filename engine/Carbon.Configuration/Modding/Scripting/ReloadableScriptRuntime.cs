// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Primitives.Random;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Thread-safe, atomically swappable <see cref="IScriptRuntime"/> wrapper supporting hot-reload without interrupting
/// world lifecycle observers or slash-command dispatchers (ADR-071).
/// </summary>
public sealed class ReloadableScriptRuntime : IScriptRuntime
{
    private volatile IScriptRuntime _current;

    /// <summary>Initializes a new instance of the <see cref="ReloadableScriptRuntime"/> class.</summary>
    public ReloadableScriptRuntime(IScriptRuntime? initial = null) =>
        _current = initial ?? ScriptRuntime.Empty;

    /// <inheritdoc/>
    public int RuleCount => _current.RuleCount;

    /// <inheritdoc/>
    public IReadOnlyList<ScriptCommandDefinition> RegisteredCommands => _current.RegisteredCommands;

    /// <summary>Atomically replaces the active compiled script runtime after a transactional reload.</summary>
    public void Replace(IScriptRuntime next) =>
        _current = next ?? throw new ArgumentNullException(nameof(next));

    /// <inheritdoc/>
    public int ExecuteEvent(ScriptEventKind eventKind, in ScriptEvent args, IScriptContext context, ref DeterministicRandom rng) =>
        _current.ExecuteEvent(eventKind, in args, context, ref rng);

    /// <inheritdoc/>
    public ScriptCommandStatus ExecuteCommand(
        string commandName, in ScriptEvent args, IScriptContext context, ref DeterministicRandom rng, Func<string, bool> mayRun) =>
        _current.ExecuteCommand(commandName, in args, context, ref rng, mayRun);
}
