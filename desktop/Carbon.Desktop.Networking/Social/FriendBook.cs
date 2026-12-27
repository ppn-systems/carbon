// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Player;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Turns what the server says about friends and blocked players into the lists the HUD reads.</summary>
internal static class FriendBook
{
    /// <summary>Gets the friends of a pushed list, those online first.</summary>
    public static FriendEntry[] From(FriendListChangedEvent pkt)
    {
        string[] names = pkt.Names ?? [];
        FriendEntry[] friends = new FriendEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            friends[i] = new FriendEntry(
                names[i] ?? string.Empty,
                Column.At(pkt.Online, i, (byte)0) != 0,
                HeroVitals.AtLeast(Column.At(pkt.Powers, i, 0UL)),
                Column.At(pkt.ClassIds, i, (byte)255),
                Column.At(pkt.LastOnlineUnixSeconds, i, 0L));
        }

        return Sorted(friends);
    }

    /// <summary>Gets the friends after one of them came, went or changed; none when the player is not one.</summary>
    public static FriendEntry[]? After(IReadOnlyList<FriendEntry> current, FriendPresenceChangedEvent pkt)
    {
        FriendEntry[] friends = new FriendEntry[current.Count];
        bool found = false;
        for (int i = 0; i < friends.Length; i++)
        {
            FriendEntry f = current[i];
            if (string.Equals(f.Name, pkt.Name, StringComparison.OrdinalIgnoreCase))
            {
                f = f with
                {
                    Online = pkt.Online,
                    Power = pkt.Power > 0UL ? pkt.Power : f.Power,
                    ClassId = pkt.ClassId,
                    LastOnlineUnixSeconds = pkt.Online ? 0L : pkt.LastOnlineUnixSeconds,
                };
                found = true;
            }

            friends[i] = f;
        }

        return found ? Sorted(friends) : null;
    }

    /// <summary>Gets the blocked names, in order.</summary>
    public static string[] Blocked(BlockedListChangedEvent pkt)
    {
        string[] raw = pkt.Names ?? [];
        string[] copy = new string[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            copy[i] = raw[i] ?? string.Empty;
        }

        Array.Sort(copy, StringComparer.OrdinalIgnoreCase);
        return copy;
    }

    private static FriendEntry[] Sorted(FriendEntry[] friends)
    {
        Array.Sort(friends, static (a, b) =>
        {
            int c = b.Online.CompareTo(a.Online);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return friends;
    }
}
