// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>Who to tell after someone joined: the guild's online members, everyone online, and the guilds whose applications changed.</summary>
internal sealed record GuildJoined(string Name, List<ulong> Members, List<ulong> Everyone, HashSet<Guid> TouchedGuilds);
