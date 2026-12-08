// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Pre-validated, pre-clamped compiled action step paired with its O(1) <see cref="IModScriptActionExecutor"/>
/// (ADR-069).
/// </summary>
internal readonly record struct CompiledModScriptAction(
    ModScriptActionType Type,
    IModScriptActionExecutor Executor,
    string Text,
    bool HasPlaceholders,
    string Target,
    int Count,
    int Amount,
    float DurationSeconds,
    int Level)
{
    public string FormatText(in ModScriptEventData args)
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
