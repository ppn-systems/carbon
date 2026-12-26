// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>
/// How low vegetation leans: with the wind everywhere, and away from the feet of the figures nearest the middle of the view.
/// </summary>
internal sealed class GrassBend
{
    /// <summary>The most feet kept each frame; the ones nearer the middle of the view win.</summary>
    public const int MaxFeet = 64;

    private readonly Vector2[] _feet = new Vector2[MaxFeet];
    private readonly FoliageTrampleCache _trample = new();
    private Vector2 _middle;
    private int _count;

    /// <summary>Gets the feet kept.</summary>
    public ReadOnlySpan<Vector2> Feet => _feet.AsSpan(0, _count);

    /// <summary>Forgets the feet of the last frame.</summary>
    /// <param name="middle">The point the feet of this frame are ranked from.</param>
    public void Clear(Vector2 middle)
    {
        _middle = middle;
        _count = 0;
    }

    /// <summary>Keeps a figure's feet; when the list is full it replaces the farthest, if these are nearer.</summary>
    public void Add(Vector2 feet)
    {
        if (_count < MaxFeet)
        {
            _feet[_count++] = feet;
            return;
        }

        int farthest = 0;
        float distance = -1f;
        for (int i = 0; i < MaxFeet; i++)
        {
            float d = Vector2.DistanceSquared(_feet[i], _middle);
            if (d > distance)
            {
                distance = d;
                farthest = i;
            }
        }

        if (Vector2.DistanceSquared(feet, _middle) < distance)
        {
            _feet[farthest] = feet;
        }
    }

    /// <summary>Lets every plant stand again, with the feet of the last frame.</summary>
    public void Forget()
    {
        _trample.Forget();
        _count = 0;
    }

    /// <summary>Starts the smoothing of a frame.</summary>
    /// <param name="time">Animation time in seconds.</param>
    public void BeginFrame(float time) => _trample.BeginFrame(time);

    /// <summary>Gets how far the top of a prop is pushed sideways; zero for what nothing bends.</summary>
    /// <param name="prop">The prop.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="wind">The wind strength of the frame.</param>
    /// <param name="tileSize">Tile edge in world units.</param>
    /// <param name="trampled">Whether figures bend it too (Medium and up).</param>
    public float Sway(in MapProp prop, float time, float wind, float tileSize, bool trampled)
    {
        if (!FoliageTrample.IsTrampleable(prop.Type))
        {
            return 0f;
        }

        float sway = WindField.SwayWithStrength(time, prop.WorldPosition, wind, prop.Scale) * 0.5f;
        if (!trampled)
        {
            return sway;
        }

        float target = FoliageTrample.Bend(prop.WorldPosition, this.Feet);
        int tileX = (int)MathF.Floor(prop.WorldPositionX / tileSize);
        int tileY = (int)MathF.Floor(prop.WorldPositionY / tileSize);
        return sway + _trample.Smooth(FoliageTrampleCache.TileKey(tileX, tileY), target);
    }
}
