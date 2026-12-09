// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Thread-safe, atomically swappable catalog indexing registered <see cref="ISlashCommand"/> instances by canonical
/// verb and aliases (ADR-065, ADR-071).
/// </summary>
public sealed class CommandRegistry
{
    private readonly IReadOnlyList<ISlashCommand> _builtInCommands;
    private volatile RegistrySnapshot _snapshot;

    /// <summary>Initializes a new instance of the <see cref="CommandRegistry"/> class.</summary>
    public CommandRegistry(IReadOnlyList<ISlashCommand> commands)
        : this(commands, [])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandRegistry"/> class with immutable built-in commands and
    /// hot-reloadable extension commands (ADR-071).
    /// </summary>
    public CommandRegistry(IReadOnlyList<ISlashCommand> builtInCommands, IReadOnlyList<ISlashCommand> extensionCommands)
    {
        ArgumentNullException.ThrowIfNull(builtInCommands);
        ArgumentNullException.ThrowIfNull(extensionCommands);
        _builtInCommands = [.. builtInCommands];
        _snapshot = BuildSnapshot(_builtInCommands, extensionCommands);
    }

    /// <summary>Gets commands in registration order (used by <c>/help</c> and tree sync).</summary>
    public IReadOnlyList<ISlashCommand> Ordered => _snapshot.Ordered;

    /// <summary>Looks up a command by primary name or alias (case-insensitive).</summary>
    public bool TryGet(string verb, [NotNullWhen(true)] out ISlashCommand? command) =>
        _snapshot.ByVerb.TryGetValue(verb, out command);

    /// <summary>Atomically replaces active extension commands while protecting built-in commands (ADR-071).</summary>
    public void ReplaceExtensions(IReadOnlyList<ISlashCommand> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        _snapshot = BuildSnapshot(_builtInCommands, extensions);
    }

    private static RegistrySnapshot BuildSnapshot(
        IReadOnlyList<ISlashCommand> builtInCommands,
        IReadOnlyList<ISlashCommand> extensions)
    {
        List<ISlashCommand> merged = [.. builtInCommands];
        AppendNonColliding(merged, extensions);

        Dictionary<string, ISlashCommand> map = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < merged.Count; i++)
        {
            ISlashCommand cmd = merged[i];
            map[cmd.Descriptor.Name] = cmd;
            if (!cmd.Descriptor.Aliases.IsDefaultOrEmpty)
            {
                for (int a = 0; a < cmd.Descriptor.Aliases.Length; a++)
                {
                    map[cmd.Descriptor.Aliases[a]] = cmd;
                }
            }
        }

        return new RegistrySnapshot(merged, map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));
    }

    private sealed record RegistrySnapshot(
        IReadOnlyList<ISlashCommand> Ordered,
        FrozenDictionary<string, ISlashCommand> ByVerb);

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
