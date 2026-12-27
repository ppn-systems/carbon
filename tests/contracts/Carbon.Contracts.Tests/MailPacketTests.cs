// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Mail.S2C;
using FluentAssertions;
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
        using ClaimMail claim = new() { MailId = ulong.MaxValue / 3 };
        using ClaimMail claimed = ClaimMail.Deserialize(claim.Serialize());
        using DeleteMail delete = new() { MailId = 41UL };
        using DeleteMail deleted = DeleteMail.Deserialize(delete.Serialize());
        using MarkMailRead read = new() { MailId = 42UL };
        using MarkMailRead marked = MarkMailRead.Deserialize(read.Serialize());

        Assert.Equal((query.Open, query.Page), (queried.Open, queried.Page));
        Assert.Equal((send.Recipient, send.Text, send.Gold), (sent.Recipient, sent.Text, sent.Gold));
        Assert.Equal(send.Items.Select(static i => (i.Slot, i.ItemId, i.Quantity)), sent.Items.Select(static i => (i.Slot, i.ItemId, i.Quantity)));
        Assert.Equal((claim.MailId, delete.MailId, read.MailId), (claimed.MailId, deleted.MailId, marked.MailId));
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
            Letters =
            [
                new()
                {
                    MailId = 42,
                    IsReturned = true,
                    SenderName = "Bình",
                    Text = "Chào",
                    Gold = 500L,
                    SecondsLeft = 3600,
                    Items =
                    [
                        new()
                        {
                            ItemId = 9,
                            Quantity = 3,
                            Durability = 12.5f,
                            UpgradeLevel = 6,
                            EnchantLines = 0x8301_0204UL,
                            EnchantCount = 2,
                            Sockets = 0x0401,
                        },
                    ],
                },
            ],
        };
        using ListMailReply copy = ListMailReply.Deserialize(page.Serialize());
        using MailNoticeEvent notice = new() { Request = MailRequestKind.Send, Result = MailResultCode.InboxFull, Unread = 4 };
        using MailNoticeEvent noticed = MailNoticeEvent.Deserialize(notice.Serialize());

        Assert.Equal(
            (page.Page, page.Total, page.Unread, page.Postage, page.PostagePerItem, page.GoldPercent, page.MaxGold),
            (copy.Page, copy.Total, copy.Unread, copy.Postage, copy.PostagePerItem, copy.GoldPercent, copy.MaxGold));
        copy.Letters.Should().BeEquivalentTo(page.Letters, static o => o.WithStrictOrdering().ComparingByMembers<MailLetterWire>());
        Assert.Equal((notice.Request, notice.Result, notice.Unread), (noticed.Request, noticed.Result, noticed.Unread));
    }
}
