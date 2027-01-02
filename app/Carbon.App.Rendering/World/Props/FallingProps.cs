// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// The props on their way out, at most <see cref="Capacity"/>: the one longest gone makes room. A fixed table, so nothing
/// allocates per frame.
/// </summary>
internal sealed class FallingProps
{
    /// <summary>The age of a prop that stands until it is released, or until it has waited its longest.</summary>
    public const float Held = -HeroAttackTiming.MaxHeldSeconds;

    /// <summary>Props that can be leaving at once.</summary>
    public const int Capacity = 8;

    private readonly FallingProp[] _props = new FallingProp[Capacity];
    private readonly bool[] _thudded = new bool[Capacity];
    private int _count;

    /// <summary>Gets how many are leaving.</summary>
    public int Count => _count;

    /// <summary>Gets the one at <paramref name="index"/>.</summary>
    public FallingProp this[int index] => _props[index];

    /// <summary>
    /// Gets the side a tree falls to: away from whoever struck it from the side, never onto a wall while the other side is
    /// free, and else by the tree's own <paramref name="hash"/>.
    /// </summary>
    /// <param name="fromStriker">From the striker to the tree; zero when the striker is not the local hero.</param>
    /// <param name="wallLeft">Whether a wall stands within two tiles to the left.</param>
    /// <param name="wallRight">Whether a wall stands within two tiles to the right.</param>
    /// <param name="hash">The tree's own number.</param>
    public static int SideFor(Vector2 fromStriker, bool wallLeft, bool wallRight, uint hash)
    {
        if (wallLeft != wallRight)
        {
            return wallLeft ? 1 : -1;
        }

        // Struck from the north or the south there is no side to be pushed to.
        if (MathF.Abs(fromStriker.X) > MathF.Abs(fromStriker.Y) * 0.4f && fromStriker.X != 0f)
        {
            return fromStriker.X > 0f ? 1 : -1;
        }

        return (hash & 1u) == 0u ? 1 : -1;
    }

    /// <summary>Takes <paramref name="prop"/> to be shown leaving; with <see cref="Held"/> it stands until released, or the longest wait is over.</summary>
    public void Add(in MapProp prop, int tileX, int tileY, PropFallKind kind, int side, float age = 0f)
    {
        if (_count == Capacity)
        {
            this.RemoveAt(0);
        }

        _props[_count] = new FallingProp(prop, tileX, tileY, kind, side, age);
        _thudded[_count] = false;
        _count++;
    }

    /// <summary>Ages them and lets go of the ones that are gone.</summary>
    public void Update(float dt)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            _props[i] = _props[i] with { Age = _props[i].Age + dt };

            // A tree that never got to say it landed is kept until it has.
            if (_props[i].Age >= PropFallPose.EndSeconds(_props[i].Kind) && (_thudded[i] || PropFallPose.ThudSeconds(_props[i].Kind) <= 0f))
            {
                this.RemoveAt(i);
            }
        }
    }

    /// <summary>Gets whether a prop of the tile still stands, waiting for the blade: what the map has there is not shown yet.</summary>
    public bool IsHeld(int tileX, int tileY)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_props[i].Age < 0f && _props[i].TileX == tileX && _props[i].TileY == tileY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lets the held prop of a tile go, and gives it.</summary>
    public bool TryRelease(int tileX, int tileY, out FallingProp prop)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_props[i].Age < 0f && _props[i].TileX == tileX && _props[i].TileY == tileY)
            {
                _props[i] = _props[i] with { Age = 0f };
                prop = _props[i];
                return true;
            }
        }

        prop = default;
        return false;
    }

    /// <summary>Takes one that has just met the ground; each does so once.</summary>
    public bool TryTakeThud(out FallingProp prop)
    {
        for (int i = 0; i < _count; i++)
        {
            float thud = PropFallPose.ThudSeconds(_props[i].Kind);
            if (!_thudded[i] && thud > 0f && _props[i].Age >= thud)
            {
                _thudded[i] = true;
                prop = _props[i];
                return true;
            }
        }

        prop = default;
        return false;
    }

    /// <summary>Gets whether a rock still stands on the tile, so its rubble is not shown yet.</summary>
    public bool Hides(int tileX, int tileY)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_props[i].TileX == tileX && _props[i].TileY == tileY &&
                (_props[i].Kind == PropFallKind.Rock || (_props[i].Kind == PropFallKind.Shatter && _props[i].Age < GreatRockShatter.RubbleSeconds)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Forgets everything, as on entering another world.</summary>
    public void Clear() => _count = 0;

    private void RemoveAt(int index)
    {
        Array.Copy(_props, index + 1, _props, index, _count - index - 1);
        Array.Copy(_thudded, index + 1, _thudded, index, _count - index - 1);
        _count--;
    }
}
