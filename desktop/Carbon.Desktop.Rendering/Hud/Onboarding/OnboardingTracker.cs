// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

/// <summary>
/// Picks the one first-session hint to show: the first hint, in file order, that is not done and whose trigger has
/// fired. A hint is done when the player dismisses it or after <see cref="AutoDoneSeconds"/> on screen. Client only;
/// the done ids and the on/off switch persist in <c>settings.ini</c>.
/// </summary>
public sealed class OnboardingTracker
{
    /// <summary>Seconds a hint stays on screen before it counts as done by itself.</summary>
    public const float AutoDoneSeconds = 20f;

    private readonly IReadOnlyList<OnboardingHint> _hints;
    private readonly HashSet<string> _done = new(StringComparer.Ordinal);
    private readonly bool[] _fired = new bool[4];
    private float _shownSeconds;

    /// <summary>Initializes a new instance of the <see cref="OnboardingTracker"/> class.</summary>
    /// <param name="hints">Hints in the order they show.</param>
    /// <param name="doneIds">Comma-separated ids already done (from <c>settings.ini</c>).</param>
    /// <param name="enabled">Whether hints show at all.</param>
    public OnboardingTracker(IReadOnlyList<OnboardingHint> hints, string doneIds, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(hints);
        ArgumentNullException.ThrowIfNull(doneIds);
        _hints = hints;
        this.IsEnabled = enabled;
        foreach (string id in doneIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            _ = _done.Add(id);
        }
    }

    /// <summary>Gets a value indicating whether hints show at all.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>Gets or sets a value indicating whether hints are held back this session (screenshot runs).</summary>
    public bool IsSuppressed { get; set; }

    /// <summary>Gets the hint on screen, or <see langword="null"/>.</summary>
    public OnboardingHint? Current { get; private set; }

    /// <summary>Gets the comma-separated ids that are done, for <c>settings.ini</c>.</summary>
    public string DoneIds => string.Join(',', _done);

    /// <summary>Records that <paramref name="trigger"/> happened; it stays fired for the session.</summary>
    public void Signal(OnboardingTrigger trigger) => _fired[(int)trigger] = true;

    /// <summary>Gets whether <paramref name="trigger"/> has fired this session.</summary>
    public bool HasFired(OnboardingTrigger trigger) => _fired[(int)trigger];

    /// <summary>Advances the on-screen time and picks the next hint.</summary>
    /// <returns><see langword="true"/> when a hint became done by itself, so the caller can persist <see cref="DoneIds"/>.</returns>
    public bool Step(float frameDt)
    {
        if (!this.IsEnabled || this.IsSuppressed)
        {
            this.Current = null;
            return false;
        }

        if (this.Current is not null)
        {
            _shownSeconds += MathF.Max(0f, frameDt);
            if (_shownSeconds < AutoDoneSeconds)
            {
                return false;
            }

            this.Dismiss();
            return true;
        }

        for (int i = 0; i < _hints.Count; i++)
        {
            OnboardingHint hint = _hints[i];
            if (_fired[(int)hint.Trigger] && !_done.Contains(hint.Id))
            {
                this.Current = hint;
                _shownSeconds = 0f;
                break;
            }
        }

        return false;
    }

    /// <summary>Marks the hint on screen done (the Got it button).</summary>
    public void Dismiss()
    {
        if (this.Current is { } hint)
        {
            _ = _done.Add(hint.Id);
            this.Current = null;
        }
    }

    /// <summary>Turns every hint off (the Hide tips button).</summary>
    public void Disable()
    {
        this.IsEnabled = false;
        this.Current = null;
    }

    /// <summary>Shows hint <paramref name="index"/> now, done or not (screenshot previews).</summary>
    public void Preview(int index)
    {
        if (index >= 0 && index < _hints.Count)
        {
            this.IsEnabled = true;
            this.IsSuppressed = false;
            this.Current = _hints[index];
            _shownSeconds = float.NegativeInfinity;
        }
    }
}
