// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Entities;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Turns what the server says about friends and blocked players into the lists the HUD reads.</summary>
internal static class FriendBook
{
    /// <summary>Gets the friends of a pushed list, those online first.</summary>
    public static FriendEntry[] From(FriendListChangedEvent pkt)
    {
        FriendWire[] rows = pkt.Friends ?? [];
        FriendEntry[] friends = new FriendEntry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            FriendWire row = rows[i];
            friends[i] = new FriendEntry(
                row.Name ?? string.Empty,
                row.IsOnline,
                HeroVitals.AtLeast(row.Power),
                (byte)row.ClassId,
                row.LastOnlineAtUnixMs / 1000L);
        }

        return Sorted(friends);
    }

    /// <summary>Gets the friends after one of them came, went or changed; none when the player is not one.</summary>
    public static FriendEntry[]? After(IReadOnlyList<FriendEntry> current, FriendPresenceChangedEvent pkt)
    {
        FriendWire shown = pkt.Friend;
        FriendEntry[] friends = new FriendEntry[current.Count];
        bool found = false;
        for (int i = 0; i < friends.Length; i++)
        {
            FriendEntry f = current[i];
            if (string.Equals(f.Name, shown.Name, StringComparison.OrdinalIgnoreCase))
            {
                f = f with
                {
                    Online = shown.IsOnline,
                    Power = shown.Power > 0UL ? shown.Power : f.Power,
                    ClassId = (byte)shown.ClassId,
                    LastOnlineUnixSeconds = shown.IsOnline ? 0L : shown.LastOnlineAtUnixMs / 1000L,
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
