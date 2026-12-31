// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Common.Toasts;

/// <summary>
/// Which banner waits for room at the top and which gives its place up, kept from frame to frame. A banner that would end
/// too low waits, at most <see cref="MaxWaitSeconds"/>; then it takes the place of the one that has shown longest.
/// </summary>
internal sealed class TopBannerQueue
{
    public const float MaxWaitSeconds = 6f;

    private const int Count = 4;

    private readonly float[] _shown = new float[Count];
    private readonly float[] _waited = new float[Count];
    private readonly bool[] _held = new bool[Count];
    private readonly bool[] _evicted = new bool[Count];
    private readonly bool[] _admitted = new bool[Count];

    /// <summary>Gets whether <paramref name="banner"/> waits: it is neither drawn nor does its time run.</summary>
    public bool IsHeld(TopBanner banner) => _held[(int)banner];

    /// <summary>Gets whether <paramref name="banner"/> gave its place up and is to be taken down.</summary>
    public bool IsEvicted(TopBanner banner) => _evicted[(int)banner];

    /// <summary>Forgets <paramref name="banner"/>: it is not there this frame.</summary>
    public void Leave(TopBanner banner)
    {
        int i = (int)banner;
        (_shown[i], _waited[i], _held[i], _evicted[i], _admitted[i]) = (0f, 0f, false, false, false);
    }

    /// <summary>
    /// Lists the banners present in the order they are given room: the one that has waited its full time, then those on
    /// screen from the oldest, then those waiting from the longest. Gives how many were written to <paramref name="order"/>.
    /// </summary>
    public int Order(ReadOnlySpan<bool> present, Span<TopBanner> order)
    {
        int overdue = -1;
        for (int i = 0; i < Count; i++)
        {
            if (present[i] && _waited[i] >= MaxWaitSeconds && (overdue < 0 || _waited[i] > _waited[overdue]))
            {
                overdue = i;
            }
        }

        if (overdue >= 0)
        {
            this.EvictOldest(present);
        }

        int count = 0;
        for (int i = 0; i < Count; i++)
        {
            if (!present[i] || _evicted[i])
            {
                continue;
            }

            int at = count++;
            while (at > 0 && this.Before((TopBanner)i, order[at - 1]))
            {
                order[at] = order[at - 1];
                at--;
            }

            order[at] = (TopBanner)i;
        }

        return count;
    }

    /// <summary>
    /// Gets whether <paramref name="banner"/> is to show whatever room is left: it has waited its full time, or was let in
    /// after it and has not left since.
    /// </summary>
    public bool IgnoresRoom(TopBanner banner) => _admitted[(int)banner] || _waited[(int)banner] >= MaxWaitSeconds;

    /// <summary>Records that <paramref name="banner"/> has its place this frame.</summary>
    public void Show(TopBanner banner, float frameDt)
    {
        int i = (int)banner;
        _admitted[i] |= _waited[i] >= MaxWaitSeconds;
        _shown[i] += MathF.Max(0f, frameDt) + float.Epsilon;
        _waited[i] = 0f;
        _held[i] = false;
    }

    /// <summary>Records that <paramref name="banner"/> waits this frame.</summary>
    public void Hold(TopBanner banner, float frameDt)
    {
        int i = (int)banner;
        _waited[i] += MathF.Max(0f, frameDt);
        _held[i] = true;
    }

    private bool Before(TopBanner a, TopBanner b)
    {
        int i = (int)a;
        int j = (int)b;
        bool overdueI = _waited[i] >= MaxWaitSeconds;
        bool overdueJ = _waited[j] >= MaxWaitSeconds;
        if (overdueI != overdueJ)
        {
            // Those on screen keep their rows; the overdue one comes after them, in the room the oldest left.
            return overdueI ? _shown[j] <= 0f : _shown[i] > 0f;
        }

        return _shown[i] != _shown[j] ? _shown[i] > _shown[j] : _waited[i] > _waited[j];
    }

    private void EvictOldest(ReadOnlySpan<bool> present)
    {
        int oldest = -1;
        for (int i = 0; i < Count; i++)
        {
            if (present[i] && !_evicted[i] && _shown[i] > 0f && (oldest < 0 || _shown[i] > _shown[oldest]))
            {
                oldest = i;
            }
        }

        if (oldest >= 0)
        {
            _evicted[oldest] = true;
            _held[oldest] = true;
        }
    }
}
