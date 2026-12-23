// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.WorldBoss;

/// <summary>A reward not paid yet: the character, its turn and until when an absent one may come back.</summary>
internal readonly record struct BossClaim(Guid CharacterId, long Turn, long ExpiresUnixSeconds);
