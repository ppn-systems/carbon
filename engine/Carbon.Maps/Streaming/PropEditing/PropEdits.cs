// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>The ways the natural props of a world change.</summary>
public sealed class PropEdits
{
    internal PropEdits(PropStrikes strikes, PropStateReceiver received, TreeTending trees, PropRegrowth regrowth, PropRestoring restoring)
    {
        this.Strikes = strikes;
        this.Received = received;
        this.Trees = trees;
        this.Regrowth = regrowth;
        this.Restoring = restoring;
    }

    /// <summary>Gets the striking of props.</summary>
    public PropStrikes Strikes { get; }

    /// <summary>Gets the taking over of prop states the server tells of.</summary>
    public PropStateReceiver Received { get; }

    /// <summary>Gets the planting and staging of trees.</summary>
    public TreeTending Trees { get; }

    /// <summary>Gets the coming back of felled and mined props.</summary>
    public PropRegrowth Regrowth { get; }

    /// <summary>Gets the coming back of props that wait for a time of the real clock.</summary>
    public PropRestoring Restoring { get; }
}
