// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>
/// A button or row that has turned into something else under the pointer takes no click for a moment: the second half of
/// a double click was aimed at what stood there before. The pause is the one of the question before a deletion
/// (<see cref="AskFirst{T}.MinSeconds"/>). A window shows what the control means each frame and asks before it acts;
/// a change the player made themselves (another pick, a scroll) is forgotten instead. Times are seconds on the caller's
/// clock.
/// </summary>
/// <typeparam name="T">What a press on the control would do, or to whom.</typeparam>
public sealed class UiChangeGuard<T>
{
    private T? _meaning;
    private bool _shown;
    private double _changedAt = double.NegativeInfinity;

    /// <summary>Takes what the control means at <paramref name="now"/>.</summary>
    public void Show(T meaning, double now)
    {
        if (_shown && !EqualityComparer<T>.Default.Equals(_meaning, meaning))
        {
            _changedAt = now;
        }

        _meaning = meaning;
        _shown = true;
    }

    /// <summary>Gets whether a press at <paramref name="now"/> is meant for what the control says now.</summary>
    public bool Takes(T meaning, double now)
    {
        this.Show(meaning, now);
        return now - _changedAt >= AskFirst<bool>.MinSeconds;
    }

    /// <summary>Drops what was shown: the next meaning is no change.</summary>
    public void Forget()
    {
        _shown = false;
        _meaning = default;
        _changedAt = double.NegativeInfinity;
    }
}
