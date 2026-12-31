// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Input;

/// <summary>The player's keys. The file holds only what differs from <see cref="KeyBindings.Default"/>.</summary>
public sealed class KeySettings : IPlayerFileGroup
{
    // The entries of the file taken so far, in its order.
    private readonly List<(GameAction Action, InputBinding Binding)> _stored = [];

    /// <summary>Gets the table of bindings.</summary>
    public KeyBindings Bindings { get; } = new();

    /// <inheritdoc/>
    public string Prefix => "keys";

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        if (!KeyBindings.TryGetAction(name, out GameAction action) || !InputBinding.TryParse(value, out InputBinding binding) ||
            !KeyBindings.CanBind(action, binding) || (!binding.IsNone && _stored.Exists(entry => entry.Binding == binding)))
        {
            return false;
        }

        _stored.Add((action, binding));
        this.Bindings.Load(_stored);
        return true;
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries()
    {
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            GameAction action = (GameAction)i;
            if (this.Bindings[action] != KeyBindings.Default(action))
            {
                yield return (KeyBindings.Id(action), this.Bindings[action].ToSetting());
            }
        }
    }
}
