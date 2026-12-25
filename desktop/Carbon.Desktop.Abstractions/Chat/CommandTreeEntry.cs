// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>A command of the server as <c>CommandTreeSync</c> (<c>0x5017</c>, ADR-065) listed it.</summary>
/// <param name="Name">Canonical lowercase command verb (without leading slash).</param>
/// <param name="Aliases">Optional command aliases.</param>
/// <param name="Shape">What the command takes; <see langword="null"/> when nothing can be completed (ADR-132).</param>
/// <param name="Note">The description of a command that has no shape, such as a mod's.</param>
public sealed record CommandTreeEntry(string Name, string[] Aliases, CommandShape? Shape, string Note = "")
{
    private string? _displayText;

    /// <summary>Gets the canonical slash-prefixed verb (<c>"/name"</c>).</summary>
    public string DisplayText => _displayText ??= "/" + this.Name;

    /// <summary>Parses a wire entry of <see cref="CommandTreeWireCodec"/>.</summary>
    public static bool TryParse(string? wireEntry, out CommandTreeEntry entry)
    {
        if (!CommandTreeWireCodec.TryDecode(wireEntry, out string name, out string[] aliases, out CommandShape? shape, out string note))
        {
            entry = default!;
            return false;
        }

        entry = new CommandTreeEntry(name, aliases, shape, note);
        return true;
    }
}
