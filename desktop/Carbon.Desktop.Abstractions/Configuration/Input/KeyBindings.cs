// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration.Input;

/// <summary>
/// The one table of key bindings: the input controller polls it, the Controls page edits it, hints name keys from it,
/// and <c>settings.ini</c> stores as <c>keys.</c> lines only what differs from <see cref="Default"/>.
/// </summary>
public sealed class KeyBindings
{
    /// <summary>The number of actions.</summary>
    public const int ActionCount = (int)GameAction.Skill9 + 1;

    private static readonly string[] s_ids =
    [
        "move_up", "move_down", "move_left", "move_right", "sprint", "jump", "attack", "lock_target", "interact",
        "harvest", "door", "drop", "rest", "chat", "ping", "inventory", "craft", "forge", "repair", "build", "rotate",
        "demolish", "social", "map", "codex", "quests", "pets", "hide_hud", "screenshot", "fullscreen",
        "hotbar_1", "hotbar_2", "hotbar_3", "hotbar_4", "hotbar_5", "hotbar_6", "hotbar_7", "hotbar_8", "hotbar_9",
        "skill_slot_1", "skill_slot_2", "skill_slot_3", "skill_slot_4", "skill_slot_5", "skill_slot_6", "skill_slot_7",
        "skill_slot_8", "skill_slot_9",
    ];

    // In the order of GameAction.
    private static readonly InputBinding[] s_defaults =
    [
        Bind(InputKey.W), Bind(InputKey.S), Bind(InputKey.A), Bind(InputKey.D), Bind(InputKey.ShiftLeft), Bind(InputKey.Space), InputBinding.Of(InputButton.Left),
        Bind(InputKey.Tab), Bind(InputKey.F), Bind(InputKey.G), Bind(InputKey.V), Bind(InputKey.X), Bind(InputKey.T), Bind(InputKey.Slash), Bind(InputKey.AltLeft), Bind(InputKey.E), Bind(InputKey.C),
        Bind(InputKey.U), Bind(InputKey.N), Bind(InputKey.B), Bind(InputKey.R), Bind(InputKey.Z), Bind(InputKey.O), Bind(InputKey.M), Bind(InputKey.J), Bind(InputKey.L), Bind(InputKey.K),
        Bind(InputKey.F1), Bind(InputKey.F12), Bind(InputKey.F11),
        Bind(InputKey.Number1), Bind(InputKey.Number2), Bind(InputKey.Number3), Bind(InputKey.Number4), Bind(InputKey.Number5), Bind(InputKey.Number6),
        Bind(InputKey.Number7), Bind(InputKey.Number8), Bind(InputKey.Number9),

        // Few letters are free, so the nine skills share the number row with Ctrl.
        WithCtrl(InputKey.Number1), WithCtrl(InputKey.Number2), WithCtrl(InputKey.Number3), WithCtrl(InputKey.Number4), WithCtrl(InputKey.Number5),
        WithCtrl(InputKey.Number6), WithCtrl(InputKey.Number7), WithCtrl(InputKey.Number8), WithCtrl(InputKey.Number9),
    ];

    private readonly InputBinding[] _bindings = new InputBinding[ActionCount];
    private readonly HashSet<InputKey> _modified = [];

    /// <summary>Initializes a new instance of the <see cref="KeyBindings"/> class holding the defaults.</summary>
    public KeyBindings() => this.Reset();

    /// <summary>Gets the binding of <paramref name="action"/>.</summary>
    public InputBinding this[GameAction action] => _bindings[(int)action];

    /// <summary>Returns the stable id used in <c>settings.ini</c> and in locale keys and placeholders.</summary>
    public static string Id(GameAction action) => s_ids[(int)action];

    /// <summary>Finds the action whose <see cref="Id"/> is <paramref name="id"/>.</summary>
    public static bool TryGetAction(string id, out GameAction action)
    {
        int index = Array.IndexOf(s_ids, id);
        action = (GameAction)Math.Max(index, 0);
        return index >= 0;
    }

    /// <summary>Returns the binding <paramref name="action"/> starts with.</summary>
    public static InputBinding Default(GameAction action) => s_defaults[(int)action];

    /// <summary>
    /// Returns whether <paramref name="action"/> may take <paramref name="binding"/>. Tab also walks a window's controls,
    /// so only the target lock has it. Full screen works while the player types, so it takes only a key that types
    /// nothing: a function key, a Ctrl binding or a side mouse button.
    /// </summary>
    public static bool CanBind(GameAction action, InputBinding binding)
    {
        if (action == GameAction.Fullscreen && !binding.IsNone)
        {
            return binding.Ctrl || binding.Key is >= InputKey.F1 and <= InputKey.F25 ||
                binding.Button is InputButton.Button4 or InputButton.Button5;
        }

        return binding.Key != InputKey.Tab || action == GameAction.LockTarget;
    }

    /// <summary>Returns whether some action is bound to Ctrl with <paramref name="key"/>.</summary>
    public bool HasCtrlBinding(InputKey key) => _modified.Contains(key);

    /// <summary>Returns the action bound to <paramref name="button"/>, or <see langword="null"/>.</summary>
    public GameAction? ActionOn(InputButton button)
    {
        for (int i = 0; i < _bindings.Length; i++)
        {
            if (_bindings[i].Button == button)
            {
                return (GameAction)i;
            }
        }

        return null;
    }

    /// <summary>
    /// Binds <paramref name="action"/>. When another action holds that key the two swap; <see cref="InputBinding.None"/>
    /// clears the action. A key <see cref="CanBind"/> refuses changes nothing, and the action that would take such a key
    /// in a swap is cleared instead.
    /// </summary>
    /// <returns>The action that took the old binding, or <see langword="null"/>.</returns>
    public GameAction? Assign(GameAction action, InputBinding binding)
    {
        if (!CanBind(action, binding))
        {
            return null;
        }

        InputBinding previous = _bindings[(int)action];
        GameAction? swapped = null;
        for (int i = 0; !binding.IsNone && i < _bindings.Length; i++)
        {
            if (i != (int)action && _bindings[i] == binding)
            {
                _bindings[i] = CanBind((GameAction)i, previous) ? previous : InputBinding.None;
                swapped = (GameAction)i;
            }
        }

        _bindings[(int)action] = binding;
        this.Index();
        return swapped;
    }

    /// <summary>Restores every default.</summary>
    public void Reset()
    {
        for (int i = 0; i < _bindings.Length; i++)
        {
            _bindings[i] = Default((GameAction)i);
        }

        this.Index();
    }

    /// <summary>Returns whether both tables bind every action alike.</summary>
    public bool SameAs(KeyBindings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return _bindings.AsSpan().SequenceEqual(other._bindings);
    }

    /// <summary>Takes every binding of <paramref name="other"/>.</summary>
    public void CopyFrom(KeyBindings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        other._bindings.AsSpan().CopyTo(_bindings);
        this.Index();
    }

    /// <summary>
    /// Takes the stored entries of a file as a whole, over the defaults: an action nothing is stored for has its default,
    /// or no key when a stored entry took it. The entries hold no binding twice and none that <see cref="CanBind"/> refuses.
    /// </summary>
    internal void Load(IReadOnlyList<(GameAction Action, InputBinding Binding)> stored)
    {
        this.Reset();
        Span<bool> isStored = stackalloc bool[ActionCount];
        foreach ((GameAction action, InputBinding binding) in stored)
        {
            _bindings[(int)action] = binding;
            isStored[(int)action] = true;
        }

        for (int i = 0; i < _bindings.Length; i++)
        {
            foreach ((_, InputBinding binding) in stored)
            {
                if (!isStored[i] && !binding.IsNone && _bindings[i] == binding)
                {
                    _bindings[i] = InputBinding.None;
                }
            }
        }

        this.Index();
    }

    private static InputBinding Bind(InputKey key) => InputBinding.Of(key);

    private static InputBinding WithCtrl(InputKey key) => InputBinding.Of(key, ctrl: true);

    private void Index()
    {
        _modified.Clear();
        for (int i = 0; i < _bindings.Length; i++)
        {
            if (_bindings[i].Ctrl)
            {
                _ = _modified.Add(_bindings[i].Key);
            }
        }
    }
}
