// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Immutable catalog indexing registered <see cref="ISlashCommand"/> instances by canonical verb and aliases (ADR-065).
/// </summary>
public sealed class CommandRegistry
{
    private readonly FrozenDictionary<string, ISlashCommand> _byVerb;

    /// <summary>Initializes a new instance of the <see cref="CommandRegistry"/> class.</summary>
    public CommandRegistry(IReadOnlyList<ISlashCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        this.Ordered = commands;

        Dictionary<string, ISlashCommand> map = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < commands.Count; i++)
        {
            ISlashCommand cmd = commands[i];
            map[cmd.Descriptor.Name] = cmd;
            if (!cmd.Descriptor.Aliases.IsDefaultOrEmpty)
            {
                for (int a = 0; a < cmd.Descriptor.Aliases.Length; a++)
                {
                    map[cmd.Descriptor.Aliases[a]] = cmd;
                }
            }
        }

        _byVerb = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets commands in registration order (used by <c>/help</c> and tree sync).</summary>
    public IReadOnlyList<ISlashCommand> Ordered { get; }

    /// <summary>Looks up a command by primary name or alias (case-insensitive).</summary>
    public bool TryGet(string verb, [NotNullWhen(true)] out ISlashCommand? command) =>
        _byVerb.TryGetValue(verb, out command);

    /// <summary>
    /// Appends lower-precedence extension commands (e.g. mod commands) whose primary verb and aliases do not collide
    /// with any built-in command already present in <paramref name="builtInCommands"/>.
    /// </summary>
    internal static void AppendNonColliding(List<ISlashCommand> builtInCommands, IReadOnlyList<ISlashCommand> extensions)
    {
        ArgumentNullException.ThrowIfNull(builtInCommands);
        ArgumentNullException.ThrowIfNull(extensions);
        if (extensions.Count == 0)
        {
            return;
        }

        HashSet<string> claimed = new(builtInCommands.Count * 2, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < builtInCommands.Count; i++)
        {
            AddClaimedVerbs(builtInCommands[i].Descriptor, claimed);
        }

        for (int i = 0; i < extensions.Count; i++)
        {
            ISlashCommand ext = extensions[i];
            if (!Collides(ext.Descriptor, claimed))
            {
                builtInCommands.Add(ext);
                AddClaimedVerbs(ext.Descriptor, claimed);
            }
        }
    }

    private static bool Collides(CommandDescriptor descriptor, HashSet<string> claimed)
    {
        if (claimed.Contains(descriptor.Name))
        {
            return true;
        }

        if (!descriptor.Aliases.IsDefaultOrEmpty)
        {
            for (int i = 0; i < descriptor.Aliases.Length; i++)
            {
                if (claimed.Contains(descriptor.Aliases[i]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void AddClaimedVerbs(CommandDescriptor descriptor, HashSet<string> claimed)
    {
        _ = claimed.Add(descriptor.Name);
        if (!descriptor.Aliases.IsDefaultOrEmpty)
        {
            for (int i = 0; i < descriptor.Aliases.Length; i++)
            {
                _ = claimed.Add(descriptor.Aliases[i]);
            }
        }
    }
}
