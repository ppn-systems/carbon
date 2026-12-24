// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Host.Tests;

/// <summary>A wall clock a test moves by hand.</summary>
internal sealed class SettableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
