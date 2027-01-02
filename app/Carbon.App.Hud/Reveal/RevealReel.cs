// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// Which pictures a reel carries. The order is for the eye alone: it comes from the count of reveals this client has
/// shown, never from a seed of the world, and says nothing of any chance.
/// </summary>
internal static class RevealReel
{
    /// <summary>
    /// The item at place <paramref name="place"/> of the reel <paramref name="reel"/>. Place <paramref name="length"/> is the
    /// thing won; the places before it, and the one after it that the overshoot peeks at, are passing pictures.
    /// </summary>
    public static ushort ItemAt(RevealContent content, int reel, int place, int length, uint shown)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (place == length)
        {
            return content.Prizes[reel].ItemId;
        }

        ReadOnlySpan<ushort> passing = content.Passing;
        if (passing.IsEmpty)
        {
            return content.Prizes[(int)(Mix(shown, reel, place) % (uint)content.Prizes.Length)].ItemId;
        }

        // A step through the list from a random start, so that no picture follows itself.
        uint start = Mix(shown, reel, 0);
        return passing[(int)((start + (uint)place) % (uint)passing.Length)];
    }

    private static uint Mix(uint shown, int reel, int place)
    {
        uint x = (shown * 0x9E3779B1u) ^ ((uint)reel * 0x85EBCA77u) ^ ((uint)place * 0xC2B2AE3Du);
        x ^= x >> 15;
        x *= 0x2C1B3C6Du;
        return x ^ (x >> 13);
    }
}
