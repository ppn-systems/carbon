// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Pre-validated, pre-clamped compiled action step paired with its O(1) <see cref="IScriptActionExecutor"/>
/// (ADR-069).
/// </summary>
internal readonly record struct CompiledScriptAction(
    ScriptActionKind Type,
    IScriptActionExecutor Executor,
    string Text,
    bool HasPlaceholders,
    string Target,
    int Count,
    int Amount,
    float DurationSeconds,
    int Level)
{
    public string FormatText(in ScriptEvent args)
    {
        if (string.IsNullOrEmpty(this.Text) || !this.HasPlaceholders)
        {
            return this.Text;
        }

        return this.Text
            .Replace("{player}", args.PlayerName, StringComparison.Ordinal)
            .Replace("{world}", args.WorldId, StringComparison.Ordinal)
            .Replace("{monster}", args.MonsterId, StringComparison.Ordinal);
    }
}
