// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social;

/// <summary>What the sign column of a row says: who someone is to the player, or what kind of offer it is.</summary>
internal enum SocialSign : byte
{
    None = 0,
    Online = 1,
    Offline = 2,
    Leader = 3,
    Officer = 4,
    Friend = 5,
    Party = 6,
    Guild = 7,
    Blocked = 8,
}
