// Copyright (c) 2026 PPN Systems. All rights reserved.
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>An online member who asks something of their guild.</summary>
internal readonly record struct GuildActor(SocialMember Member, Guild Guild);
