// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Mail.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of mail (ADR-110 D7).</summary>
public sealed class MailPacketTests
{
    [Fact]
    public void QuerySendAndCommand_RoundTrip_KeepEveryField()
    {
        using ListMail query = new() { Open = true, Page = 6 };
        using ListMail queried = ListMail.Deserialize(query.Serialize());
        using SendMail send = new()
        {
            Recipient = "Bình",
            Text = "Gửi bạn",
            Gold = 100_000_000L,
            Items = [new BagItemWire { Slot = 0, ItemId = 9, Quantity = 1 }, new BagItemWire { Slot = 35, ItemId = 1234, Quantity = 99 }],
        };
        using SendMail sent = SendMail.Deserialize(send.Serialize());
        using MailCommand command = new() { Action = MailRequestKind.Claim, Id = ulong.MaxValue / 3 };
        using MailCommand commanded = MailCommand.Deserialize(command.Serialize());

        Assert.Equal((query.Open, query.Page), (queried.Open, queried.Page));
        Assert.Equal((send.Recipient, send.Text, send.Gold), (sent.Recipient, sent.Text, sent.Gold));
        Assert.Equal(send.Items.Select(static i => (i.Slot, i.ItemId, i.Quantity)), sent.Items.Select(static i => (i.Slot, i.ItemId, i.Quantity)));
        Assert.Equal((command.Action, command.Id), (commanded.Action, commanded.Id));
    }

    [Fact]
    public void PageAndNotice_RoundTrip_KeepEveryColumn()
    {
        using ListMailReply page = new()
        {
            Page = 3,
            Total = 49,
            Unread = 2,
            Postage = 20,
            PostagePerItem = 30,
            GoldPercent = 2,
            MaxGold = 100_000_000L,
            Ids = [42],
            LetterFlags = [MailLimits.Returned],
            SenderNames = ["Bình"],
            Texts = ["Chào"],
            Gold = [500L],
            SecondsLeft = [3600],
            ItemCounts = [1],
            ItemIds = [9],
            Quantities = [3],
            Durabilities = [12.5f],
            UpgradeLevels = [6],
            EnchantLines = [0x8301_0204UL],
            EnchantCounts = [2],
            Sockets = [0x0401],
        };
        using ListMailReply copy = ListMailReply.Deserialize(page.Serialize());
        using MailNoticeEvent notice = new() { Request = MailRequestKind.Send, Result = MailResultCode.InboxFull, Id = 7UL, Unread = 4 };
        using MailNoticeEvent noticed = MailNoticeEvent.Deserialize(notice.Serialize());

        Assert.Equal(
            (page.Page, page.Total, page.Unread, page.Postage, page.PostagePerItem, page.GoldPercent, page.MaxGold),
            (copy.Page, copy.Total, copy.Unread, copy.Postage, copy.PostagePerItem, copy.GoldPercent, copy.MaxGold));
        Assert.Equal(page.Ids, copy.Ids);
        Assert.Equal(page.LetterFlags, copy.LetterFlags);
        Assert.Equal(page.SenderNames, copy.SenderNames);
        Assert.Equal(page.Texts, copy.Texts);
        Assert.Equal(page.Gold, copy.Gold);
        Assert.Equal(page.SecondsLeft, copy.SecondsLeft);
        Assert.Equal(page.ItemCounts, copy.ItemCounts);
        Assert.Equal(page.ItemIds, copy.ItemIds);
        Assert.Equal(page.Quantities, copy.Quantities);
        Assert.Equal(page.Durabilities, copy.Durabilities);
        Assert.Equal(page.UpgradeLevels, copy.UpgradeLevels);
        Assert.Equal(page.EnchantLines, copy.EnchantLines);
        Assert.Equal(page.EnchantCounts, copy.EnchantCounts);
        Assert.Equal(page.Sockets, copy.Sockets);
        Assert.Equal((notice.Request, notice.Result, notice.Id, notice.Unread), (noticed.Request, noticed.Result, noticed.Id, noticed.Unread));
    }
}
