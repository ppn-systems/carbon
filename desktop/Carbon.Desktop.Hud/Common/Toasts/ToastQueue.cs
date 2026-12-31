// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud.Common.Toasts;

/// <summary>
/// Which toasts are on screen and when each goes: a repeat bumps the one that shows instead of stacking a copy, the
/// oldest makes room past <see cref="ToastFeedWidget.MaxToasts"/>, and longer lines and warnings stay longer.
/// </summary>
internal sealed class ToastQueue
{
    private const float BaseSeconds = 2.8f;
    private const float SecondsPerChar = 0.03f;
    private const float MaxLengthBonus = 2.2f;
    private const float AttentionBonus = 1f;

    private readonly List<Toast> _toasts = new(ToastFeedWidget.MaxToasts + 1);

    /// <summary>Gets the toasts, the top one first.</summary>
    public IReadOnlyList<Toast> Toasts => _toasts;

    /// <summary>Gets a counter that changes whenever a toast arrives, repeats or goes.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets how long a toast with <paramref name="message"/> stays.</summary>
    public static float LifetimeFor(string message, NoticeTone tone) =>
        BaseSeconds + MathF.Min(message.Length * SecondsPerChar, MaxLengthBonus) + (tone is NoticeTone.Warning or NoticeTone.Error ? AttentionBonus : 0f);

    public void Push(string message, NoticeTone tone)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        string text = message.Trim();
        float life = LifetimeFor(text, tone);
        this.Revision++;
        for (int i = 0; i < _toasts.Count; i++)
        {
            Toast toast = _toasts[i];
            if (toast.Tone == tone && string.Equals(toast.Message, text, StringComparison.Ordinal))
            {
                toast.Repeat(life);
                _toasts.RemoveAt(i);
                _toasts.Add(toast);
                return;
            }
        }

        _toasts.Add(new Toast(text, tone, life));
        if (_toasts.Count > ToastFeedWidget.MaxToasts)
        {
            this.DropOne();
        }
    }

    public void Step(float seconds)
    {
        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            if (!_toasts[i].Step(seconds))
            {
                _toasts.RemoveAt(i);
                this.Revision++;
            }
        }
    }

    // A warning or error keeps its full time: the oldest other toast makes room, even when it is the new one.
    private void DropOne()
    {
        for (int i = 0; i < _toasts.Count; i++)
        {
            if (_toasts[i].Tone is not (NoticeTone.Warning or NoticeTone.Error))
            {
                _toasts.RemoveAt(i);
                return;
            }
        }

        _toasts.RemoveAt(0);
    }
}
