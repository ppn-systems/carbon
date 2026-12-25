// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Testing;

/// <summary>
/// The clock a test moves by hand. Wall time and timestamp are one value, so code that measures a duration sees
/// exactly the time the test let pass, and nothing of the machine's clock.
/// </summary>
internal sealed class ManualClock : TimeProvider
{
    /// <summary>What a clock reads when the test names no start: half past noon UTC on a Wednesday without a festival, between two world boss turns.</summary>
    public static readonly DateTimeOffset DefaultStart = new(2026, 6, 10, 12, 30, 0, TimeSpan.Zero);

    /// <summary>Creates a clock that reads <see cref="DefaultStart"/>.</summary>
    public ManualClock()
        : this(DefaultStart)
    {
    }

    /// <summary>Creates a clock that reads <paramref name="start"/>.</summary>
    public ManualClock(DateTimeOffset start) => this.Now = start;

    /// <summary>Gets or sets what the clock reads.</summary>
    public DateTimeOffset Now { get; set; }

    /// <summary>Gets or sets what happens each time the wall clock is read: a hook into the middle of a call, or a fault.</summary>
    public Action? Reading { get; set; }

    // Local time is UTC too, so that what a test reads does not depend on the machine's time zone.
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        this.Reading?.Invoke();
        return this.Now;
    }

    public override long GetTimestamp() => this.Now.UtcTicks;

    /// <summary>Moves the clock by <paramref name="by"/>.</summary>
    public void Advance(TimeSpan by) => this.Now += by;
}
