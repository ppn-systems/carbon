// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>The things there are for a house to keep, and which of them a household takes.</summary>
internal sealed class HouseShelf
{
    private const int Most = 32; // the drawings of one place a household chooses among

    private IReadOnlyList<CompiledHouseArt> _things = [];

    /// <summary>Gets a number that changes when other drawings are put up.</summary>
    public int Revision { get; private set; }

    /// <summary>Puts up the drawings of the art in use.</summary>
    public void Use(IReadOnlyList<CompiledHouseArt>? things)
    {
        things ??= [];
        if (!ReferenceEquals(things, _things))
        {
            _things = things;
            this.Revision++;
        }
    }

    /// <summary>
    /// Fills <paramref name="into"/> with different things for a household, the same ones for the same
    /// <paramref name="hash"/>, and returns how many there are. Nobody takes nothing.
    /// </summary>
    public int Pick(HouseThingPlace place, HouseUses use, HouseWalls walls, uint hash, Span<CompiledHouseArt> into)
    {
        Span<int> suited = stackalloc int[Most];
        int count = 0;
        for (int i = 0; i < _things.Count && count < Most; i++)
        {
            CompiledHouseArt thing = _things[i];
            if (thing.Place == place && (thing.Homes & use) != 0 && (thing.Walls & walls) != 0)
            {
                suited[count++] = i;
            }
        }

        int taken = Math.Min(into.Length, count);
        uint draw = hash;
        for (int i = 0; i < taken; i++)
        {
            int at = i + (int)(draw % (uint)(count - i));
            draw = unchecked((draw * 0x2C1B3C6Du) + 0x9E3779B1u) ^ (draw >> 15);
            (suited[i], suited[at]) = (suited[at], suited[i]);
            into[i] = _things[suited[i]];
        }

        return taken;
    }

    /// <summary>Gets what the front wall of a roof of this style is made of.</summary>
    public static HouseWalls WallsOf(RoofStyle style) =>
        style is RoofStyle.Slate or RoofStyle.Metal ? HouseWalls.Stone :
        style == RoofStyle.FlatClay ? HouseWalls.Clay :
        HouseWalls.Plaster;
}
