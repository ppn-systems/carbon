// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Networking.Session;
using Carbon.Simulation.ECS;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// Which character the client plays and where its predicted body stands: the identity every part of the session needs.
/// World entry writes it; the rest only reads it, except the reconciliation that moves <see cref="VisualOffset"/>.
/// </summary>
/// <param name="world">The replicated world the avatar lives in.</param>
internal sealed class LocalAvatar(ReplicatedWorld world)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private volatile bool _isWorldReady;
    private Vector2 _swungAt;
    private double _swungSeconds = double.NegativeInfinity;
    private (int X, int Y) _harvestedAt;
    private double _harvestedSeconds = double.NegativeInfinity;

    /// <summary>How long after a blow the server's answer to it is still taken for the hero's own.</summary>
    private const double AnswerSeconds = 2.0;

    /// <summary>Gets or sets the predicted entity, <see cref="Entity.Null"/> outside a world.</summary>
    public Entity Entity { get; set; } = Entity.Null;

    /// <summary>Gets or sets the server's network id of the player.</summary>
    public ulong NetworkId { get; set; }

    /// <summary>Gets or sets the character in the world, empty when none is.</summary>
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets whose that character's things are, as the server said on entry (ADR-204).</summary>
    public ulong OwnerId { get; set; }

    /// <summary>Gets or sets the name of that character.</summary>
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Gets or sets the world's tile size in pixels.</summary>
    public float TileSize { get; set; } = 32f;

    /// <summary>Records that the hero swung towards <paramref name="aim"/>.</summary>
    public void RecordSwing(Vector2 aim, double nowSeconds)
    {
        _swungAt = aim;
        _swungSeconds = nowSeconds;
    }

    /// <summary>
    /// Takes the swing on record as answered when it aimed at the tile a moment ago: a swing has one answer, so what
    /// arrives for the tile afterwards, such as the progress of a repair, is not taken for it.
    /// </summary>
    public bool TryAnswerSwing(int tileX, int tileY, float tileSize, double nowSeconds)
    {
        if (nowSeconds - _swungSeconds > AnswerSeconds ||
            (int)MathF.Floor(_swungAt.X / tileSize) != tileX ||
            (int)MathF.Floor(_swungAt.Y / tileSize) != tileY)
        {
            return false;
        }

        _swungSeconds = double.NegativeInfinity;
        return true;
    }

    /// <summary>
    /// Records that the harvest key struck a tile. It can lie past a tool swing's reach, and a warning about that strike
    /// is still the hero's own.
    /// </summary>
    public void RecordHarvest(int tileX, int tileY, double nowSeconds)
    {
        _harvestedAt = (tileX, tileY);
        _harvestedSeconds = nowSeconds;
    }

    /// <summary>Takes the harvest on record as answered when it struck the tile a moment ago: it has one answer.</summary>
    public bool TryAnswerHarvest(int tileX, int tileY, double nowSeconds)
    {
        if (nowSeconds - _harvestedSeconds > AnswerSeconds || _harvestedAt != (tileX, tileY))
        {
            return false;
        }

        _harvestedSeconds = double.NegativeInfinity;
        return true;
    }

    /// <summary>Forgets the harvest on record: the tile was one of a world that is being left.</summary>
    public void ForgetHarvest() => _harvestedSeconds = double.NegativeInfinity;

    /// <summary>Gets or sets what is left of the last correction, added to the drawn position while it fades.</summary>
    public Vector2 VisualOffset { get; set; }

    /// <summary>Gets whether a world is loaded and the predicted entity is in it.</summary>
    public bool IsReady =>
        _isWorldReady ||
        (_world.ChunkWorld is not null && _world.Simulation is not null && this.Entity.IsValid);

    /// <summary>Gets the drawn position of the player, zero without one.</summary>
    public Vector2 Position
    {
        get
        {
            lock (_world.Gate)
            {
                return this.PositionLocked;
            }
        }
    }

    /// <summary>Gets <see cref="Position"/> for a caller that holds the world lock.</summary>
    public Vector2 PositionLocked =>
        this.IsAliveLocked
            ? _world.Simulation!.History.GetInterpolatedPosition(this.Entity) + this.VisualOffset
            : Vector2.Zero;

    /// <summary>Gets the drawn height of the jump, zero without a player.</summary>
    public float JumpHeight
    {
        get
        {
            lock (_world.Gate)
            {
                return this.IsAliveLocked ? _world.Simulation!.History.GetInterpolatedJumpHeight(this.Entity) : 0f;
            }
        }
    }

    /// <summary>Gets whether the predicted entity is alive in the simulation; read under the world lock.</summary>
    public bool IsAliveLocked => _world.Simulation is not null && _world.Simulation.Entities.IsAlive(this.Entity);

    /// <summary>Records whether the world that was just built holds the player.</summary>
    public void RefreshReadyLocked() => _isWorldReady = _world.ChunkWorld is not null && this.IsAliveLocked;

    /// <summary>Forgets the body and the world it stood in; the character stays chosen.</summary>
    public void LeaveWorldLocked()
    {
        this.Entity = Entity.Null;
        _isWorldReady = false;
        this.NetworkId = 0UL;
    }
}
