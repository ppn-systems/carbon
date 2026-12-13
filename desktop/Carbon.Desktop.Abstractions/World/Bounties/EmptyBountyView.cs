// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>Default empty <see cref="IWorldBountyView"/> for disconnected states and test fakes.</summary>
internal sealed class EmptyBountyView : IWorldBountyView
{
    public static readonly EmptyBountyView Instance = new();
    public int DayNumber => 0;
    public IReadOnlyList<BountyContractView> Contracts => [];
    public bool TryQuery(int tileX = 0, int tileY = 0) => false;
    public bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0) => false;
    public bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0) => false;
    public bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0) => false;
}
