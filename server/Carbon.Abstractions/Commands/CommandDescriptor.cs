// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Metadata describing a registered slash command: its aliases, what it takes and its base RBAC permission node
/// (ADR-065, ADR-132).
/// </summary>
public sealed record CommandDescriptor(
    string Name,
    ImmutableArray<string> Aliases,
    CommandShape Shape,
    string PermissionNode,
    bool AllowConsole = true)
{
    private string? _wireEntry;
    private string? _usage;

    /// <summary>Gets the description of a mod's command, shown where a built-in command shows its shape.</summary>
    public string? Note { get; init; }

    /// <summary>Gets the further permission nodes that each open the command as <see cref="PermissionNode"/> does.</summary>
    public ImmutableArray<string> OtherPermissionNodes { get; init; } = [];

    /// <summary>Returns whether <paramref name="caller"/> holds one of the nodes that open the command.</summary>
    public bool IsOpenTo(CommandCaller caller, ICommandAuthorization authorization)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        if (authorization.CanExecute(caller, this.PermissionNode))
        {
            return true;
        }

        foreach (string node in this.OtherPermissionNodes)
        {
            if (authorization.CanExecute(caller, node))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the usage text for people.</summary>
    public string Usage => _usage ??= this.Note ?? CommandUsageText.Of(this.Name, this.Shape);

    /// <summary>Formats this descriptor as a <see cref="Contracts.Social.S2C.CommandTreeSync"/> wire entry.</summary>
    public string ToWireEntry()
    {
        if (_wireEntry is null)
        {
            string[] aliases = this.Aliases.IsDefaultOrEmpty ? [] : [.. this.Aliases];
            _wireEntry = this.Note is { } note
                ? CommandTreeWireCodec.EncodeNote(this.Name, aliases, note)
                : CommandTreeWireCodec.Encode(this.Name, aliases, this.Shape);
        }

        return _wireEntry;
    }
}
