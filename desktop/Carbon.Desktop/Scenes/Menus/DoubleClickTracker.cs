// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Scenes.Menus;

/// <summary>Tells a second click on the same thing, soon after the first, from a new selection.</summary>
internal struct DoubleClickTracker<TKey>
    where TKey : struct, IEquatable<TKey>
{
    private const float Seconds = 0.40f;

    private bool _armed;
    private TKey _key;
    private float _time;

    /// <summary>Records a click on <paramref name="key"/> at <paramref name="time"/> and returns whether it is a double click.</summary>
    internal bool Click(TKey key, float time)
    {
        bool isDouble = _armed && _key.Equals(key) && (time - _time) <= Seconds;
        _armed = true;
        _key = key;
        _time = time;
        return isDouble;
    }
}
