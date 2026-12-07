// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Metadata describing a registered slash command, its aliases, syntax usage, and base RBAC permission node (ADR-065).
/// </summary>
public sealed record CommandDescriptor(
    string Name,
    ImmutableArray<string> Aliases,
    string Syntax,
    string PermissionNode,
    bool AllowConsole = true)
{
    private string? _wireEntry;

    /// <summary>Formats this descriptor as a non-prose <see cref="Contracts.Social.S2C.CommandTreeSync"/> wire entry (<c>"name|aliases|syntax"</c>).</summary>
    public string ToWireEntry() =>
        _wireEntry ??= CommandTreeWireCodec.Encode(
            this.Name,
            this.Aliases.IsDefaultOrEmpty ? default : this.Aliases.AsSpan(),
            this.Syntax);
}
