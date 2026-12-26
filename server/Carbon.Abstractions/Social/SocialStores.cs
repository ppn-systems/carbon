// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social;

/// <summary>Where friends and guilds are saved; each queued save picks the store that keeps its subject.</summary>
/// <param name="Friends">The friend lists.</param>
/// <param name="Guilds">The guilds and their members.</param>
/// <param name="Applications">The pending applications.</param>
public sealed record SocialStores(IFriendStore Friends, IGuildStore Guilds, IGuildApplicationStore Applications);
