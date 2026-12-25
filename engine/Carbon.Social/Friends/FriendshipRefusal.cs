// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Social.Friends;

/// <summary>Why two characters cannot become friends.</summary>
public enum FriendshipRefusal : byte
{
    /// <summary>They can.</summary>
    None = 0,

    /// <summary>They are friends already.</summary>
    AlreadyFriends = 1,

    /// <summary>The list of the one who asked is full.</summary>
    RequesterListFull = 2,

    /// <summary>The list of the one who is asked is full.</summary>
    TargetListFull = 3,
}
