// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>Sleeping a night through in a bed (ADR-200).</summary>
public interface IHeroSleep
{
    /// <summary>Gets what the server last said.</summary>
    NightSleepView Night { get; }

    /// <summary>Asks to sleep until dawn; <see langword="false"/> when there is no night to ask for.</summary>
    bool TrySleep();
}
