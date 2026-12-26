// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>A generator whose world has balloons moored out in the country (ADR-187 D10).</summary>
public interface IWildBalloonSites
{
    /// <summary>Gets where they are.</summary>
    WildBalloonResolver Balloons { get; }
}
