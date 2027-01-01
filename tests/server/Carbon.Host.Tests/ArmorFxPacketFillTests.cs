// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Hosting.Networking.Sinks.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-055: the sink's packet fill maps each armour piece's level and glow to its own wire field.</summary>
public sealed class ArmorFxPacketFillTests
{
    private static readonly ArmorVfxSnapshot s_distinct = new(
        HeadLevel: 1,
        HeadGlow: 0x11,
        ChestLevel: 2,
        ChestGlow: 0x22,
        LegsLevel: 3,
        LegsGlow: 0x33,
        FeetLevel: 4,
        FeetGlow: 0x44);

    [Fact]
    public void FillArmorFx_EquipmentChanged_MapsEveryFieldToItsOwnPiece()
    {
        using EntityEquipmentChangedEvent pkt = new();

        EntityPackets.FillArmorFx(pkt, in s_distinct);

        (pkt.HeadUpgradeLevel, pkt.ChestUpgradeLevel, pkt.LegsUpgradeLevel, pkt.FeetUpgradeLevel).Should().Be((1, 2, 3, 4));
        (pkt.HeadEnchantGlow, pkt.ChestEnchantGlow, pkt.LegsEnchantGlow, pkt.FeetEnchantGlow).Should().Be((0x11, 0x22, 0x33, 0x44));
    }

    [Fact]
    public void FillArmorFx_Spawn_MapsEveryFieldToItsOwnPiece()
    {
        using EntityEnteredViewEvent pkt = new();

        EntityPackets.FillArmorFx(pkt, in s_distinct);

        (pkt.HeadUpgradeLevel, pkt.ChestUpgradeLevel, pkt.LegsUpgradeLevel, pkt.FeetUpgradeLevel).Should().Be((1, 2, 3, 4));
        (pkt.HeadEnchantGlow, pkt.ChestEnchantGlow, pkt.LegsEnchantGlow, pkt.FeetEnchantGlow).Should().Be((0x11, 0x22, 0x33, 0x44));
    }
}
