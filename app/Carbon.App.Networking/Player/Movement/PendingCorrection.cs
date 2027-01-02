// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Networking.Core;

namespace Carbon.App.Networking.Player.Movement;

/// <summary>
/// The newest server position of the local player that prediction has not been reconciled with yet. Written on network
/// threads and read by the frame, both under the world lock.
/// </summary>
internal sealed class PendingCorrection
{
    private RowTick _rowTick;
    private bool _hasPosition;

    /// <summary>Gets the newest predicted tick the server had processed.</summary>
    public uint AckTick { get; private set; }

    /// <summary>Gets the server's position.</summary>
    public Vector2 Position { get; private set; }

    /// <summary>Gets the server's velocity.</summary>
    public Vector2 Velocity { get; private set; }

    /// <summary>Gets whether the position is still to be reconciled.</summary>
    public bool IsPending { get; private set; }

    /// <summary>
    /// Takes the server position of the batch of <paramref name="serverTick"/>; <see langword="false"/> for a batch older
    /// than the last one taken, which changes nothing.
    /// </summary>
    public bool Set(ulong serverTick, uint ackTick, Vector2 position, Vector2 velocity = default)
    {
        if (!_rowTick.Takes(serverTick))
        {
            return false;
        }

        this.AckTick = ackTick;
        this.Position = position;
        this.Velocity = velocity;
        this.IsPending = true;
        _hasPosition = true;
        return true;
    }

    /// <summary>Reconciles the last position taken once more, for a prediction that was thrown away.</summary>
    public void Reopen() => this.IsPending = _hasPosition;

    /// <summary>Marks the position as reconciled.</summary>
    public void Consume() => this.IsPending = false;

    /// <summary>Drops the position and the tick it came with: its world is gone.</summary>
    public void Discard()
    {
        _rowTick = default;
        this.IsPending = false;
        _hasPosition = false;
        this.Position = Vector2.Zero;
        this.Velocity = Vector2.Zero;
    }
}
