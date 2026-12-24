// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes;

/// <summary>Tells a second click on the same list row, soon after the first, from a new selection.</summary>
internal struct DoubleClickTracker
{
    private const float Seconds = 0.40f;

    private bool _armed;
    private int _index;
    private float _time;

    /// <summary>Records a click on row <paramref name="index"/> at <paramref name="time"/> and returns whether it is a double click.</summary>
    internal bool Click(int index, float time)
    {
        bool isDouble = _armed && _index == index && (time - _time) <= Seconds;
        _armed = true;
        _index = index;
        _time = time;
        return isDouble;
    }
}
