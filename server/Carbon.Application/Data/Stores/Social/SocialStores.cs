// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Friend, guild, and guild application stores for social persistence (ADR-060).</summary>
public sealed record SocialStores(FriendStore Friends, GuildStore Guilds, GuildApplicationStore Applications);
