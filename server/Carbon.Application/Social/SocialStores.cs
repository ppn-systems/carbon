// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Data.Stores.Social;

namespace Carbon.Application.Social;

/// <summary>Friend, guild, and guild application stores for <see cref="SocialParts"/> (ADR-060).</summary>
public sealed record SocialStores(FriendStore Friends, GuildStore Guilds, GuildApplicationStore Applications);
