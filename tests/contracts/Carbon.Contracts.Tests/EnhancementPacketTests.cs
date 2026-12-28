// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of forge enhancement (ADR-024).</summary>
public sealed class EnhancementPacketTests
{
    [Fact]
    public void UpgradeInventoryItem_Request_CarriesOnlyTheSlotTheScrollAndTheCount()
    {
        // The client names what to enhance, which scroll to spend and how many attempts at most (ADR-197); it has no field to choose, seed or report an outcome.
        string[] fields = [.. typeof(UpgradeInventoryItem)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static p => p.GetCustomAttribute<SerializeOrderAttribute>() is not null)
            .OrderBy(static p => p.GetCustomAttribute<SerializeOrderAttribute>()!.Order)
            .Select(static p => p.Name)];

        Assert.Equal(["SlotIndex", "ProtectionItemId", "Attempts"], fields);

        using UpgradeInventoryItem request = new() { SlotIndex = 37, ProtectionItemId = 206, Attempts = 100 };
        using UpgradeInventoryItem copy = UpgradeInventoryItem.Deserialize(request.Serialize());
        Assert.Equal((ushort)37, copy.SlotIndex);
        Assert.Equal((ushort)206, copy.ProtectionItemId);
        Assert.Equal((byte)100, copy.Attempts);
    }

    [Theory]
    [InlineData((byte)0, false)]
    [InlineData((byte)1, true)]
    [InlineData((byte)10, true)]
    [InlineData((byte)100, true)]
    [InlineData((byte)101, false)]
    [InlineData((byte)255, false)]
    public void UpgradeInventoryItem_CountOutsideOneToAHundred_IsRefused(byte attempts, bool accepted)
    {
        using UpgradeInventoryItem request = new() { SlotIndex = 0, Attempts = attempts };

        Assert.Equal(accepted, request.Validate(out string? reason));
        Assert.Equal(accepted, reason is null);
    }

    [Fact]
    public void EnhancementResultAndAnnouncement_RoundTrip_KeepEveryField()
    {
        using UpgradeInventoryItemReply result = new()
        {
            Status = OpStatus.Ok,
            ItemId = 183,
            Outcome = EnhancementOutcome.Destroyed,
            NewLevel = 0,
            ProtectionConsumed = false,
            Attempts = 23,
            PreviousLevel = 8,
            GoldSpent = 5_000_000_000L,
            ScrollsSpent = 4,
            Stop = SeriesStop.Broken,
            Materials = [new() { ItemId = 12, Quantity = 23 }, new() { ItemId = 19, Quantity = 46 }],
        };
        using UpgradeInventoryItemReply copy = UpgradeInventoryItemReply.Deserialize(result.Serialize());
        Assert.Equal(OpStatus.Ok, copy.Status);
        Assert.Equal((ushort)183, copy.ItemId);
        Assert.Equal(EnhancementOutcome.Destroyed, copy.Outcome);
        Assert.Equal((byte)0, copy.NewLevel);
        Assert.False(copy.ProtectionConsumed);
        Assert.Equal((byte)23, copy.Attempts);
        Assert.Equal((byte)8, copy.PreviousLevel);
        Assert.Equal(5_000_000_000L, copy.GoldSpent);
        Assert.Equal((byte)4, copy.ScrollsSpent);
        Assert.Equal(SeriesStop.Broken, copy.Stop);
        Assert.Equal(result.Materials, copy.Materials);

        using EnhancementAnnouncedEvent notice = new() { PlayerName = "Smith", ItemId = 31, Outcome = EnhancementOutcome.Success, Level = 8 };
        using EnhancementAnnouncedEvent noticeCopy = EnhancementAnnouncedEvent.Deserialize(notice.Serialize());
        Assert.Equal("Smith", noticeCopy.PlayerName);
        Assert.Equal((ushort)31, noticeCopy.ItemId);
        Assert.Equal(EnhancementOutcome.Success, noticeCopy.Outcome);
        Assert.Equal((byte)8, noticeCopy.Level);
    }

    [Fact]
    public void EnhancementOutcome_WireValues_AreStable()
    {
        Assert.Equal(0, (byte)EnhancementOutcome.None);
        Assert.Equal(1, (byte)EnhancementOutcome.Success);
        Assert.Equal(2, (byte)EnhancementOutcome.NoChange);
        Assert.Equal(3, (byte)EnhancementOutcome.Downgrade);
        Assert.Equal(4, (byte)EnhancementOutcome.Destroyed);
    }

    [Theory]
    [InlineData((byte)0, false)]
    [InlineData((byte)1, true)]
    [InlineData((byte)100, true)]
    [InlineData((byte)101, false)]
    [InlineData((byte)255, false)]
    public void DrillSocket_CountOutsideOneToAHundred_IsRefused(byte attempts, bool accepted)
    {
        using DrillSocket request = new() { SlotIndex = 0, Attempts = attempts };

        Assert.Equal(accepted, request.Validate(out string? reason));
        Assert.Equal(accepted, reason is null);
    }
}
