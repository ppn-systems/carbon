// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Hud;

/// <summary>
/// "Ask, then act" for an action that cannot be undone: the first press asks about a subject, a second press on the same
/// subject acts. A press within <see cref="MinSeconds"/> of the question is the same double click and does nothing, and a
/// changed subject (another target, another amount) is asked about again. Times are seconds on the caller's clock.
/// </summary>
/// <typeparam name="T">Everything the answer is given to.</typeparam>
public sealed class AskFirst<T>
    where T : IEquatable<T>
{
    /// <summary>A second press sooner than this is the same double click.</summary>
    public const double MinSeconds = 0.4;

    private readonly double _lifeSeconds;
    private T? _subject;
    private double _askedAt = double.NegativeInfinity;
    private bool _asked;

    /// <summary>Initializes the question.</summary>
    /// <param name="lifeSeconds">How long the question stays.</param>
    public AskFirst(double lifeSeconds = double.PositiveInfinity) => _lifeSeconds = lifeSeconds;

    /// <summary>Gets whether a question stands at <paramref name="now"/>.</summary>
    public bool IsAsking(double now) => _asked && now - _askedAt < _lifeSeconds;

    /// <summary>Gets whether the standing question is so fresh that a press now is part of the one that asked.</summary>
    public bool IsDoubleClick(double now) => _asked && now - _askedAt < MinSeconds;

    /// <summary>Gets whether the last question was about <paramref name="subject"/> and nothing has reset it.</summary>
    public bool WasAskedAbout(T subject) => _asked && EqualityComparer<T>.Default.Equals(_subject, subject);

    /// <summary>Asks about <paramref name="subject"/> at <paramref name="now"/>.</summary>
    public void Ask(T subject, double now)
    {
        _subject = subject;
        _askedAt = now;
        _asked = true;
    }

    /// <summary>Takes a press on <paramref name="subject"/>.</summary>
    /// <returns><see langword="true"/> when it confirms: act now.</returns>
    public bool Press(T subject, double now)
    {
        if (!this.IsAsking(now) || !this.WasAskedAbout(subject))
        {
            this.Ask(subject, now);
            return false;
        }

        if (this.IsDoubleClick(now))
        {
            return false;
        }

        this.Reset();
        return true;
    }

    /// <summary>Drops the question.</summary>
    public void Reset() => _asked = false;
}
