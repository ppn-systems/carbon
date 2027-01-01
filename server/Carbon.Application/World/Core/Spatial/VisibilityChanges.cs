// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>
/// What one observer's view holds after a look. Its owner keeps it and passes it again: every look clears the lists first.
/// </summary>
public sealed class VisibilityChanges
{
    /// <summary>Gets the network ids that newly came into view.</summary>
    public List<ulong> Entered { get; } = new(64);

    /// <summary>Gets the bodies that were in view before and still are.</summary>
    public List<VisibleBody> Visible { get; } = new(128);

    /// <summary>Gets the network ids that left the view.</summary>
    public List<ulong> Exited { get; } = new(64);
}
