// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>A generator whose world has outposts in the open land (ADR-205).</summary>
public interface IOutpostSites
{
    /// <summary>Gets where they are.</summary>
    OutpostResolver Outposts { get; }
}
