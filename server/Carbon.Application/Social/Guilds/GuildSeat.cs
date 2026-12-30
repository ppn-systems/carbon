// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Social.State;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Guilds;

/// <summary>A player who is online, the guild they are in and their seat there, as read under the social gate.</summary>
internal readonly record struct GuildSeat(SocialMember Member, Guild Guild, GuildMember Record);
