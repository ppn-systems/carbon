// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.World;

/// <summary>Told how every save of the worlds ended, for the server's status.</summary>
public interface IFlushObserver
{
    /// <summary>One save ran for <paramref name="duration"/>; a cancelled one is not reported.</summary>
    void FlushCompleted(TimeSpan duration, bool succeeded);
}
