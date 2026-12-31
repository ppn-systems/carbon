// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>What the result of a run tells a member they were paid.</summary>
internal readonly record struct RiftReward(int Gold, int Shards, int Scrolls, bool Mailed);
