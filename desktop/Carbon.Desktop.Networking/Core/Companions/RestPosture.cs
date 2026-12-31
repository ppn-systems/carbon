// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>
/// What was last told of one player's rest (ADR-206) and how far their figure is into the bed. The own hero and every
/// other player have one each.
/// </summary>
internal sealed class RestPosture
{
    /// <summary>Seconds it takes to lie down.</summary>
    public const float LieDownSeconds = 0.45f;

    /// <summary>Seconds it takes to get up: the body is beside the bed already.</summary>
    public const float GetUpSeconds = 0.25f;

    private int _tileX;
    private int _tileY;
    private float _settle;

    /// <summary>Gets how the server says the player rests.</summary>
    public RestMode Mode { get; private set; }

    /// <summary>Gets whether there is anything to draw of it.</summary>
    public bool IsIdle => this.Mode == RestMode.None && _settle <= 0f;

    private bool IsSleeping => this.Mode is RestMode.Sleeping or RestMode.SleepingComfortable;

    /// <summary>Takes what is told; the bed of a rest that ended is kept until the figure is out of it.</summary>
    public void Told(RestChangedEvent told)
    {
        ArgumentNullException.ThrowIfNull(told);
        this.Mode = told.Mode;
        if (this.IsSleeping)
        {
            (_tileX, _tileY) = (told.BedTileX, told.BedTileY);
        }
    }

    /// <summary>Forgets every rest.</summary>
    public void Forget() => (this.Mode, _settle) = (RestMode.None, 0f);

    /// <summary>Takes one frame.</summary>
    /// <param name="seconds">Seconds of the frame.</param>
    /// <param name="walking">Whether the player is seen to walk, who is then out of bed whatever was told.</param>
    /// <param name="still">Whether motion is reduced: there is no way into or out of the bed, only the two places.</param>
    public void Advance(float seconds, bool walking, bool still)
    {
        float target = this.IsSleeping && !walking ? 1f : 0f;
        if (still)
        {
            _settle = target;
            return;
        }

        _settle = target > _settle
            ? MathF.Min(target, _settle + (seconds / LieDownSeconds))
            : MathF.Max(target, _settle - (seconds / GetUpSeconds));
    }

    /// <summary>
    /// Gets the picture of a body at <paramref name="body"/>. A bed that is not there (broken, or of a chunk not here
    /// yet) holds nobody.
    /// </summary>
    public RestPicture Picture(ChunkWorld2D? world, Vector2 body)
    {
        BedPlace bed = default;
        // The bed told of counts from the start, before the figure has begun to settle into it.
        bool there = (_settle > 0f || this.IsSleeping) && world is not null &&
            BedSearch.TryGet(world.Buildings, world.Records, _tileX, _tileY, out bed);
        return new RestPicture(this.Mode, bed, there ? _settle : 0f, body);
    }
}
