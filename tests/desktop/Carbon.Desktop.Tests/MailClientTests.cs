// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Networking.Mail;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of mail (ADR-110): the unread count is always kept, the letters only while the window is wanted.</summary>
public sealed class MailClientTests
{
    [Fact]
    public void Page_WhileTheWindowIsNotWanted_KeepsOnlyTheUnreadCount()
    {
        MailSession mail = new(Outbox.Offline);
        using ListMailReply page = Page();

        mail.OnPage(page);

        Assert.Equal((null, 2), (mail.Active, mail.Unread));
    }

    [Fact]
    public void Page_WhileWanted_KeepsEveryFieldOfEachLetterAndItsItems()
    {
        MailSession mail = new(Outbox.Offline);
        _ = mail.TryOpen();
        using ListMailReply page = Page();

        mail.OnPage(page);

        MailContents contents = mail.Active!;
        Assert.Equal(2, contents.Letters.Count);
        MailEntry first = contents.Letters[0];
        Assert.Equal((42UL, "Ann", "hello", 500L, false, true), (first.Id, first.Sender, first.Text, first.Gold, first.Read, first.Returned));
        Assert.Equal((9u, 1, 7.5f, (byte)3), (first.Items[0].ItemId, first.Items[0].Quantity, first.Items[0].Durability, first.Items[0].UpgradeLevel));
        Assert.Equal((0x0102UL, (byte)2, (ushort)0x0401), (first.Items[0].Enchantments.PackedLines, first.Items[0].Enchantments.AppliedCount, first.Items[0].Sockets.Packed));
        Assert.Equal((5u, 7), (contents.Letters[1].Items[0].ItemId, contents.Letters[1].Items[0].Quantity));
        mail.Close();
        Assert.Null(mail.Active);
    }

    [Fact]
    public void Notice_ThatRefusesTheOpen_IsReadOnce_AndALatePageIsIgnored()
    {
        MailSession mail = new(Outbox.Offline);
        _ = mail.TryOpen();
        using MailNoticeEvent refused = new() { Request = MailRequestKind.Query, Result = MailResultCode.OutOfReach };

        mail.OnNotice(refused);

        Assert.True(mail.TryTakeReply(out MailReply reply));
        Assert.Equal(MailResultCode.OutOfReach, reply.Result);
        Assert.False(mail.TryTakeReply(out _));
        using ListMailReply late = Page();
        mail.OnPage(late);
        Assert.Null(mail.Active);
    }

    [Fact]
    public void Notice_OfAnArrival_RaisesTheUnreadCount()
    {
        MailSession mail = new(Outbox.Offline);
        using MailNoticeEvent arrived = new() { Request = MailRequestKind.Arrived, Result = MailResultCode.Ok, Unread = 3 };

        mail.OnNotice(arrived);

        Assert.Equal(3, mail.Unread);
    }

    private static ListMailReply Page() => new()
    {
        Total = 2,
        Unread = 2,
        Ids = [42, 43],
        LetterFlags = [MailLimits.Returned, MailLimits.Read],
        SenderNames = ["Ann", "Bob"],
        Texts = ["hello", ""],
        Gold = [500L, 0L],
        SecondsLeft = [3600, 60],
        ItemCounts = [1, 1],
        ItemIds = [9, 5],
        Quantities = [1, 7],
        Durabilities = [7.5f, 0f],
        UpgradeLevels = [3, 0],
        EnchantLines = [0x0102UL, 0UL],
        EnchantCounts = [2, 0],
        Sockets = [0x0401, 0],
    };
}
