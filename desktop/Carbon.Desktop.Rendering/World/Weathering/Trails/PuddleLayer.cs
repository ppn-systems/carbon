// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The puddles of the view. A square is asked once, and again when the buildings change; its rows are kept until the level
/// of the puddles moves by a sixteenth. Allocation-free once its squares have been asked.
/// </summary>
internal sealed class PuddleLayer
{
    private const int Side = 16; // squares held along each axis, more than a view shows
    private const float LevelSteps = 16f;

    private readonly Square[] _squares = new Square[Side * Side];
    private ChunkWorld2D? _world;
    private int _level;

    /// <summary>Initializes a new instance of the <see cref="PuddleLayer"/> class with room for every square it can hold.</summary>
    public PuddleLayer()
    {
        for (int i = 0; i < _squares.Length; i++)
        {
            _squares[i] = new Square();
        }
    }

    /// <summary>Gets whether any puddle holds water at the level drawn last.</summary>
    public bool Stand => _level / LevelSteps > PuddleShape.Dry;

    /// <summary>Sets the world and how full the puddles are, before anything asks or draws.</summary>
    public void Follow(ChunkWorld2D world, float puddles)
    {
        _world = world;
        _level = (int)MathF.Ceiling(puddles * LevelSteps);
    }

    /// <summary>Draws the puddles of <paramref name="view"/>.</summary>
    public void Draw(GeometryBatch batch, in RectangleF view, ColorRgba sky, float night, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.Stand || _world is null)
        {
            return;
        }

        float side = PuddlePlaces.SquareTiles * _world.TileSize;
        int lastX = (int)MathF.Floor((view.X + view.Width) / side);
        int lastY = (int)MathF.Floor((view.Y + view.Height) / side);
        for (int sy = (int)MathF.Floor(view.Y / side); sy <= lastY; sy++)
        {
            for (int sx = (int)MathF.Floor(view.X / side); sx <= lastX; sx++)
            {
                Square square = this.At(sx, sy);
                if (square.Has)
                {
                    PuddlePainter.Draw(batch, in square.Spot, square.Shape, sky, night, time);
                }
            }
        }
    }

    /// <summary>Draws what the puddles of <paramref name="view"/> give back of the lamps and the moon.</summary>
    public void DrawGleams(GeometryBatch batch, in RectangleF view, ReadOnlySpan<PointLight> lights, float night)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.Stand || _world is null)
        {
            return;
        }

        float side = PuddlePlaces.SquareTiles * _world.TileSize;
        int lastX = (int)MathF.Floor((view.X + view.Width) / side);
        int lastY = (int)MathF.Floor((view.Y + view.Height) / side);
        for (int sy = (int)MathF.Floor(view.Y / side); sy <= lastY; sy++)
        {
            for (int sx = (int)MathF.Floor(view.X / side); sx <= lastX; sx++)
            {
                Square square = this.At(sx, sy);
                if (square.Has)
                {
                    PuddleGleam.Draw(batch, in square.Spot, square.Shape, lights, night);
                }
            }
        }
    }

    /// <summary>Gets the puddle whose water covers <paramref name="at"/>.</summary>
    public bool TryFind(Vector2 at, out PuddleSpot spot, out PuddleShape shape)
    {
        spot = default;
        shape = null!;
        if (!this.Stand || _world is null)
        {
            return false;
        }

        float side = PuddlePlaces.SquareTiles * _world.TileSize;
        Square square = this.At((int)MathF.Floor(at.X / side), (int)MathF.Floor(at.Y / side));
        if (!square.Has || !square.Shape.Holds(
                (int)MathF.Floor((at.X - square.Spot.Corner.X) / PuddleSpot.Cell),
                (int)MathF.Floor((at.Y - square.Spot.Corner.Y) / PuddleSpot.Cell)))
        {
            return false;
        }

        spot = square.Spot;
        shape = square.Shape;
        return true;
    }

    /// <summary>Gets the puddle of a square, if it has one that holds water.</summary>
    public bool TryGetSquare(int sx, int sy, out PuddleSpot spot)
    {
        spot = default;
        if (!this.Stand || _world is null)
        {
            return false;
        }

        Square square = this.At(sx, sy);
        spot = square.Spot;
        return square.Has && square.Shape.Rows > 0;
    }

    private Square At(int sx, int sy)
    {
        Square square = _squares[(((sy % Side) + Side) % Side * Side) + (((sx % Side) + Side) % Side)];
        int revision = _world!.Buildings.Revision;
        if (square.World != _world || square.X != sx || square.Y != sy || square.Revision != revision)
        {
            (square.World, square.X, square.Y, square.Revision, square.Level) = (_world, sx, sy, revision, -1);
            square.Has = PuddlePlaces.TryFind(_world, sx, sy, out square.Spot);
        }

        if (square.Has && square.Level != _level)
        {
            square.Level = _level;
            square.Shape.Fill(in square.Spot, _level / LevelSteps);
        }

        return square;
    }

    private sealed class Square
    {
        public ChunkWorld2D? World;
        public int X;
        public int Y;
        public int Revision;
        public int Level = -1;
        public bool Has;
        public PuddleSpot Spot;

        public PuddleShape Shape { get; } = new();
    }
}
