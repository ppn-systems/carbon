// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social;

namespace Carbon.Application.Social.Applications;

/// <summary>What one member's application list becomes after their rank changed; no view clears it.</summary>
internal sealed record ApplicationSync(ulong ConnectionId, GuildApplicationsView? View);
