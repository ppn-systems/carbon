// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>Where one figure stands, how it moves and which way it faces, and the path it is drawn along.</summary>
internal sealed class FigureMotion
{
    private readonly SnapshotInterpolationBuffer _path = new(16);

    /// <summary>Initializes a figure at <paramref name="position"/>, facing down.</summary>
    public FigureMotion(Vector2 position, Vector2 velocity)
    {
        this.Position = position;
        this.Velocity = velocity;
    }

    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public Vector2 FacingDir { get; private set; } = new(0f, 1f);
    public float JumpHeight { get; private set; }
    /// <summary>Gets how many points the path holds.</summary>
    public int PathPoints => _path.Count;

    /// <summary>
    /// Takes the figure's row of a delta batch (columns shorter than <paramref name="index"/> are skipped) and turns to face
    /// a fast enough velocity.
    /// </summary>
    public void Take(EntityDeltaBatchEvent pkt, int index)
    {
        ReadOnlySpan<float> posX = pkt.PositionsX.Span;
        ReadOnlySpan<float> posY = pkt.PositionsY.Span;
        if (index < posX.Length && index < posY.Length)
        {
            this.Position = new Vector2(posX[index], posY[index]);
        }

        ReadOnlySpan<float> velX = pkt.VelocitiesX.Span;
        ReadOnlySpan<float> velY = pkt.VelocitiesY.Span;
        if (index < velX.Length && index < velY.Length)
        {
            this.Velocity = new Vector2(velX[index], velY[index]);
            if (this.Velocity.LengthSquared() > 4f)
            {
                this.Face(Vector2.Normalize(this.Velocity));
            }
        }

        ReadOnlySpan<float> jumpHeights = pkt.JumpHeights.Span;
        if (index < jumpHeights.Length)
        {
            this.JumpHeight = jumpHeights[index];
        }
    }

    /// <summary>Puts a point on the path at <paramref name="time"/>, in seconds of the server.</summary>
    public void Record(double time) => _ = _path.PushSnapshot(new TransformSnapshot(
        time,
        this.Position,
        this.Velocity,
        Rotation: 0f,
        JumpHeight: this.JumpHeight));

    /// <summary>
    /// Gets where the figure is drawn at <paramref name="time"/>, in seconds of the server: on its path, or where it
    /// stands while it has none.
    /// </summary>
    public TransformSnapshot Sample(double time) => _path.Count > 0
        ? _path.Sample(time)
        : new TransformSnapshot(time, this.Position, this.Velocity, Rotation: 0f, JumpHeight: this.JumpHeight);

    /// <summary>Faces along <paramref name="direction"/>, a unit vector.</summary>
    public void Face(Vector2 direction) => this.FacingDir = direction;

    /// <summary>Faces <paramref name="point"/>, unless it is no place or where the figure stands.</summary>
    public void TurnTowards(Vector2 point)
    {
        Vector2 toward = point - this.Position;
        if (float.IsFinite(toward.X) && float.IsFinite(toward.Y) && toward.LengthSquared() > 1e-4f)
        {
            this.Face(Vector2.Normalize(toward));
        }
    }
}
