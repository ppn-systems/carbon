// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Social.Friends;

/// <summary>Whether two characters can become friends (ADR-060), asked when one asks and again when the other accepts.</summary>
public static class Friendship
{
    /// <summary>Judges one friendship.</summary>
    /// <param name="alreadyFriends">Whether they are friends now.</param>
    /// <param name="requesterFriends">Friends of the one who asked.</param>
    /// <param name="targetFriends">Friends of the one who is asked.</param>
    public static FriendshipRefusal Judge(bool alreadyFriends, int requesterFriends, int targetFriends) =>
        alreadyFriends ? FriendshipRefusal.AlreadyFriends
            : requesterFriends >= SocialLimits.MaxFriends ? FriendshipRefusal.RequesterListFull
            : targetFriends >= SocialLimits.MaxFriends ? FriendshipRefusal.TargetListFull
            : FriendshipRefusal.None;
}
