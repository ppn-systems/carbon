// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Session;

/// <summary>The round trip to the server, as the HUD and the debug panel read it. The session asks; they know no transport.</summary>
public interface ILinkPing
{
    /// <summary>Gets the round trip to the server.</summary>
    PingReading Ping { get; }

    /// <summary>A frame's step of the measure, in the menus as in the world; it asks only when it is time.</summary>
    void MeasurePing();
}
