// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The newest server position of the local player that prediction has not been reconciled with yet. Written on network
/// threads and read by the frame, both under the world lock.
/// </summary>
internal sealed class PendingCorrection
{
    /// <summary>Gets the newest predicted tick the server had processed.</summary>
    public uint AckTick { get; private set; }

    /// <summary>Gets the server's position.</summary>
    public Vector2 Position { get; private set; }

    /// <summary>Gets the server's velocity.</summary>
    public Vector2 Velocity { get; private set; }

    /// <summary>Gets whether the position is still to be reconciled.</summary>
    public bool IsPending { get; private set; }

    /// <summary>Takes a newer server position.</summary>
    public void Set(uint ackTick, Vector2 position, Vector2 velocity = default)
    {
        this.AckTick = ackTick;
        this.Position = position;
        this.Velocity = velocity;
        this.IsPending = true;
    }

    /// <summary>Marks the position as reconciled.</summary>
    public void Consume() => this.IsPending = false;

    /// <summary>Drops the position: its world is gone.</summary>
    public void Discard()
    {
        this.IsPending = false;
        this.Position = Vector2.Zero;
        this.Velocity = Vector2.Zero;
    }
}
