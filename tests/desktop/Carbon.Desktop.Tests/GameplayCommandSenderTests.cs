// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class GameplayCommandSenderTests
{
    [Fact]
    public async Task SendMoveInputAsync_Always_GoesUnreliableSequencedOnChannelOneWithFields()
    {
        RecordingTransport transport = new();

        await new GameplayCommandSender(transport).SendMoveInputAsync(42U, new Vector2(0.5f, -1f), sprint: true, jump: true);

        transport.Sent.Should().ContainSingle().Which.Should().Be(
            new Sent("gameplay", DeliveryMethod.UnreliableSequenced, 1, "move 42 0.5 -1 True True"),
            "movement rides the unreliable channel so a stale input is dropped");
    }

    [Fact]
    public async Task SendAttackInputAsync_Always_GoesReliableUnorderedOnChannelZeroWithFields()
    {
        RecordingTransport transport = new();

        await new GameplayCommandSender(transport).SendAttackInputAsync(7UL, new Vector2(3f, 4f), 2);

        transport.Sent.Should().ContainSingle().Which.Should().Be(new Sent("gameplay", DeliveryMethod.ReliableUnordered, 0, "attack 7 3 4 2"));
    }

    [Fact]
    public async Task SendInventoryCommands_Always_GoOverTcpWithSequenceAndExpectedItem()
    {
        RecordingTransport transport = new();
        GameplayCommandSender sender = new(transport);

        await sender.SendMoveInventorySlotAsync(1, 9, 300, 5);
        await sender.SendSplitInventorySlotAsync(2, 10, 3, 301, 6);
        await sender.SendHotbarSlotAsync(4);

        transport.Sent.Should().Equal(
            new Sent("tcp", null, null, "move-slot 1 9 300 5"),
            new Sent("tcp", null, null, "split 2 10 3 301 6"),
            new Sent("tcp", null, null, "hotbar 4"));
    }

    [Fact]
    public async Task SendStructurePlaceAsync_Always_SendsTypeAndRotationAsBytes()
    {
        RecordingTransport transport = new();

        await new GameplayCommandSender(transport).SendStructurePlaceAsync(-3, 8, StructureKind.WoodDoor, StructureRotation.East);

        transport.Sent.Should().ContainSingle().Which.Should().Be(
            new Sent("tcp", null, null, $"place -3 8 {(byte)StructureKind.WoodDoor} {(byte)StructureRotation.East}"));
    }

    [Fact]
    public async Task SendProgressionAndWorldCommands_Always_CarryTheirFields()
    {
        RecordingTransport transport = new();
        GameplayCommandSender sender = new(transport);

        await sender.SendAllocatePointAsync(PointAllocationKind.Skill, 12, 3);
        await sender.SendCharacterRespecAsync();
        await sender.SendPortalInteractAsync("alpine_peaks", 5, 6);
        await sender.SendBuildPermissionUpdateAsync("Ana", allow: false);

        transport.Sent.Should().Equal(
            new Sent("tcp", null, null, $"allocate {PointAllocationKind.Skill} 12 3"),
            new Sent("tcp", null, null, "respec 0"),
            new Sent("tcp", null, null, "portal alpine_peaks 5 6"),
            new Sent("tcp", null, null, "permission Ana False"));
    }

    private sealed record Sent(string Transport, DeliveryMethod? Delivery, byte? Channel, string Fields);

    private sealed class RecordingTransport : IGameplayPacketTransport
    {
        public List<Sent> Sent { get; } = [];

        public ValueTask SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            this.Sent.Add(new Sent("tcp", null, null, Describe(packet)));
            return ValueTask.CompletedTask;
        }

        public ValueTask SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet, DeliveryMethod deliveryMethod, byte channel)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            this.Sent.Add(new Sent("gameplay", deliveryMethod, channel, Describe(packet)));
            return ValueTask.CompletedTask;
        }

        // Read while the lease is still held: the sender returns the packet to the pool after the send completes.
        private static string Describe(object packet) => packet switch
        {
            EntityMoveInput p => $"move {p.ClientTick} {p.DirectionX} {p.DirectionY} {p.Sprint} {p.Jump}",
            EntityAttackInput p => $"attack {p.TargetNetworkId} {p.AimX} {p.AimY} {p.AbilitySlot}",
            MoveInventorySlot p => $"move-slot {p.FromSlot} {p.ToSlot} {p.ExpectedItemId} {p.SequenceId}",
            SplitInventorySlot p => $"split {p.FromSlot} {p.ToSlot} {p.Quantity} {p.ExpectedItemId} {p.SequenceId}",
            SelectHotbarSlot p => $"hotbar {p.SlotIndex}",
            MapStructurePlace p => $"place {p.TileX} {p.TileY} {p.StructureType} {p.Rotation}",
            EntityAllocatePoint p => $"allocate {p.Kind} {p.TargetId} {p.Amount}",
            CharacterRespecRequest p => $"respec {p.Reserved}",
            PortalInteract p => $"portal {p.TargetWorldId} {p.PortalTileX} {p.PortalTileY}",
            MapBuildPermissionUpdate p => $"permission {p.TargetCharacterName} {p.Allow}",
            _ => packet.GetType().Name,
        };
    }
}
