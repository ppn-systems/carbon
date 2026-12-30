// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using FluentAssertions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.ProtocolFrames;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A refused request says why, once, and a drop that does not fit says the bag is full.</summary>
public sealed class RefusalNoticesTests
{
    private readonly List<HudNotice> _shown = [];
    private readonly SyncedItemCatalog _items = new();
    private readonly InventoryContainer _bag = new(PlayerInventoryLayout.TotalCapacity);
    private long _now = 100_000;

    public static TheoryData<ushort> Requests => new(
        ItemOpCode.CraftItem,
        ItemOpCode.AddCreativeItem,
        ItemOpCode.SetCreativeSlot,
        ItemOpCode.ClearCreativeBackpack,
        ItemOpCode.MoveInventorySlot,
        ItemOpCode.SplitInventorySlot,
        ItemOpCode.SortInventory,
        ItemOpCode.DropInventoryItem,
        EntityOpCode.PickUpLoot,
        ItemOpCode.OpenChest,
        ItemOpCode.TransferChestItem,
        ItemOpCode.OpenTrader,
        ItemOpCode.RequestPlayerTrade,
        ItemOpCode.AnswerPlayerTrade,
        ItemOpCode.SetPlayerTradeOffer,
        ItemOpCode.LockPlayerTrade,
        ItemOpCode.UnlockPlayerTrade,
        ItemOpCode.ConfirmPlayerTrade,
        ItemOpCode.CancelPlayerTrade,
        ItemOpCode.QuickStackItems,
        ItemOpCode.OpenFurnace,
        ItemOpCode.TransferFurnaceItem,
        MapOpCode.PlaceStructure,
        MapOpCode.PlaceStructureBatch,
        MapOpCode.SetNoRoofZone,
        MapOpCode.DemolishStructure,
        MapOpCode.ToggleDoor,
        MapOpCode.RepairStructure,
        MapOpCode.UninstallStructure,
        MapOpCode.UsePortal,
        ItemOpCode.DestroyInventoryItem);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACatchThatDoesNotFit_SaysTheBagIsFullOnce(bool fishingFirst)
    {
        RefusalNotices notices = this.Notices();
        void Fishing() => notices.OnFishing("fishing.bag_full");
        void Pickup() => this.Refuse(notices, EntityOpCode.PickUpLoot, OpStatus.InventoryFull);

        (fishingFirst ? (System.Action)Fishing : Pickup)();
        _now += 100;
        (fishingFirst ? (System.Action)Pickup : Fishing)();

        _shown.Should().ContainSingle();
    }

    [Fact]
    public void OnDirective_AOneWayRequestRefusedAsTooFast_SaysSoOnce()
    {
        RefusalNotices notices = this.Notices();
        using Directive refused = new() { Reason = ProtocolReason.RATE_LIMITED, Arg0 = InviteToParty.StaticOpCode };

        notices.OnDirective(refused);
        notices.OnDirective(refused);

        _shown.Should().Equal(HudNotice.Warning(GameText.Get("net.rate_limited")));
    }

    [Theory]
    [InlineData(ProtocolReason.RATE_LIMITED, MapOpCode.SetBuildAccess)]
    [InlineData(ProtocolReason.RATE_LIMITED, ItemOpCode.UpgradeInventoryItem)]
    [InlineData(ProtocolReason.RATE_LIMITED, EntityOpCode.MoveCharacter)]
    [InlineData(ProtocolReason.FORBIDDEN, SocialOpCode.InviteToParty)]
    public void OnDirective_ForAWaitedRequestInputOrAnotherReason_SaysNothing(ProtocolReason reason, ushort opCode)
    {
        using Directive refused = new() { Reason = reason, Arg0 = opCode };

        this.Notices().OnDirective(refused);

        _shown.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Requests))]
    public void KeyFor_EveryRefusal_HasATextInEveryLocale(ushort opCode)
    {
        foreach (OpStatus status in Enum.GetValues<OpStatus>().Where(s => s != OpStatus.Ok))
        {
            string? key = RefusalNotices.KeyFor(opCode, status);

            key.Should().NotBeNull();
            GameText.Get(key!).Should().NotBe(key, "{0} {1} needs a text", opCode, status);
        }

        RefusalNotices.KeyFor(opCode, OpStatus.Ok).Should().BeNull();
    }

    // The server answers Conflict when the slot holds something else by now, and refuses while a trade has the bag frozen.
    [Theory]
    [InlineData(OpStatus.Conflict, "refusal.conflict")]
    [InlineData(OpStatus.Forbidden, "refusal.forbidden")]
    public void OnResult_ARefusedDestroy_SaysWhy(OpStatus status, string key)
    {
        RefusalNotices notices = this.Notices();

        this.Refuse(notices, ItemOpCode.DestroyInventoryItem, status);

        _shown.Should().Equal(HudNotice.Warning(GameText.Get(key)));
    }

    // The server pushes a refused home recall as a portal's refusal (ADR-126).
    [Theory]
    [InlineData(OpStatus.Conflict, "refusal.conflict")]
    [InlineData(OpStatus.Forbidden, "refusal.forbidden")]
    [InlineData(OpStatus.NotFound, "refusal.portal.not_found")]
    public void OnResult_ARefusedRecall_SaysWhy(OpStatus status, string key)
    {
        this.Refuse(this.Notices(), MapOpCode.UsePortal, status);

        _shown.Should().Equal(HudNotice.Warning(GameText.Get(key)));
    }

    [Fact]
    public void OnResult_ARepeatedRefusal_IsHeldBack()
    {
        RefusalNotices notices = this.Notices();

        this.Refuse(notices, MapOpCode.ToggleDoor, OpStatus.OutOfRange);
        this.Refuse(notices, MapOpCode.ToggleDoor, OpStatus.OutOfRange);
        _shown.Should().Equal(HudNotice.Warning(GameText.Get("refusal.out_of_range")));

        _now += RefusalNotices.RepeatMilliseconds;
        this.Refuse(notices, MapOpCode.ToggleDoor, OpStatus.OutOfRange);
        _shown.Should().HaveCount(2);
    }

    [Fact]
    public void OnResult_ACreativeAddWithAFullBag_SaysTheBagIsFull()
    {
        this.Refuse(this.Notices(), ItemOpCode.AddCreativeItem, OpStatus.InventoryFull);

        _shown.Should().Equal(HudNotice.Warning(GameText.Get("refusal.bag_full")));
    }

    [Fact]
    public void OnResult_AReplySomebodyElseAwaits_IsLeftAlone()
    {
        this.Refuse(this.Notices(), MapOpCode.PlantCrop, OpStatus.Forbidden);

        _shown.Should().BeEmpty();
    }

    [Fact]
    public void CheckAutoPickup_WithAFullBag_WarnsOnceInAWhile()
    {
        RefusalNotices notices = this.Notices();
        this.FillBag();
        RemoteEntityView[] drops = [Drop(position: new Vector2(10f, 0f))];

        notices.CheckAutoPickup(drops, Vector2.Zero, _bag, _items);
        _now += RefusalNotices.AutoPickupMilliseconds - 1;
        notices.CheckAutoPickup(drops, Vector2.Zero, _bag, _items);
        _shown.Should().Equal(HudNotice.Warning(GameText.Get("refusal.bag_full")));

        _now += 1;
        notices.CheckAutoPickup(drops, Vector2.Zero, _bag, _items);
        _shown.Should().HaveCount(2);
    }

    [Fact]
    public void CheckAutoPickup_ADropOutOfReachOrWithRoom_SaysNothing()
    {
        RefusalNotices notices = this.Notices();
        notices.CheckAutoPickup([Drop(position: new Vector2(10f, 0f))], Vector2.Zero, _bag, _items);
        this.FillBag();
        notices.CheckAutoPickup([Drop(position: new Vector2(100f, 0f))], Vector2.Zero, _bag, _items);

        _shown.Should().BeEmpty();
    }

    [Fact]
    public void CheckPickup_WithAFullBag_SaysSo()
    {
        this.FillBag();

        this.Notices().CheckPickup([Drop(position: default)], 7UL, _bag, _items);

        _shown.Should().Equal(HudNotice.Warning(GameText.Get("refusal.bag_full")));
    }

    [Fact]
    public void Fits_CurrencyAlwaysAndAnItemOnlyWithRoom()
    {
        this.FillBag();
        RemoteEntityView item = Drop(position: default);

        LootRoom.Fits(_bag.Slots, 1, in item).Should().BeFalse();
        LootRoom.Fits(_bag.Slots, 99, item with { ArchetypeId = 1 }).Should().BeTrue("the stack of the same item has room");
        LootRoom.Fits(_bag.Slots, 1, item with { LootCurrency = LootCurrency.Gold }).Should().BeTrue();
        _bag.SetSlot(3, ItemSlot.Empty);
        LootRoom.Fits(_bag.Slots, 1, in item).Should().BeTrue();
    }

    private static RemoteEntityView Drop(Vector2 position) =>
        new(7UL, EntityKind.LootDrop, string.Empty, position, default, 8f, 1f, 1f, ArchetypeId: 2, LootCount: 1);

    private void FillBag()
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            _bag.SetSlot(i, new ItemSlot(1, 1));
        }
    }

    private RefusalNotices Notices() => new(_shown.Add, () => _now);

    private void Refuse(RefusalNotices notices, ushort opCode, OpStatus status)
    {
        using MutationResult result = new() { RequestOpCode = opCode, Status = status };
        notices.OnResult(result);
    }
}
