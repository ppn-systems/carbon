// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Networking.Connection.Transport;

/// <summary>
/// The waits between tries: each try is followed by a longer wait, up to the last of the table, and a wait runs from the
/// end of the try before it. One try runs at a time. Not thread safe: <see cref="ConnectionState"/> guards it.
/// </summary>
/// <param name="time">The clock the waits are deadlines on.</param>
/// <param name="waits">The wait after the first try, after the second, and so on; the last one repeats.</param>
internal sealed class RetryWaits(TimeProvider time, params TimeSpan[] waits)
{
    private int _tries;
    private long _from;
    private TimeSpan _wait;

    /// <summary>Gets a value indicating whether a try is running.</summary>
    public bool IsTrying { get; private set; }

    /// <summary>Gets a value indicating whether the wait is over and no try is running.</summary>
    public bool IsDue => !this.IsTrying && time.GetElapsedTime(_from) >= _wait;

    /// <summary>Forgets the tries so far; the next one comes after <paramref name="first"/>.</summary>
    public void Restart(TimeSpan first)
    {
        _tries = 0;
        this.Arm(first);
    }

    /// <summary>Puts a try that is already due off by <paramref name="wait"/>.</summary>
    public void Postpone(TimeSpan wait)
    {
        if (time.GetElapsedTime(_from) >= _wait)
        {
            this.Arm(wait);
        }
    }

    /// <summary>Records that a try started.</summary>
    public void Begin()
    {
        _tries = Math.Min(_tries + 1, waits.Length);
        this.IsTrying = true;
    }

    /// <summary>Records that the running try ended, and starts the wait for the next one.</summary>
    public void End()
    {
        if (this.IsTrying)
        {
            this.IsTrying = false;

            // Restarted while the try ran: the wait it was given starts now.
            this.Arm(_tries > 0 ? waits[_tries - 1] : _wait);
        }
    }

    private void Arm(TimeSpan wait)
    {
        _from = time.GetTimestamp();
        _wait = wait;
    }
}
