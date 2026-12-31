// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Networking.Social;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>mail:&lt;state&gt;</c>: the mailbox with <c>empty</c>, a page of <c>unread</c> letters none of which is chosen, one
/// <c>opening</c> (its seal breaks after a moment), one <c>claim</c>ed after a moment so the frames show the parcel leave,
/// or a <c>write</c> page with nothing written. The page is pushed again each frame: the server's own would replace it.
/// </summary>
internal sealed class MailPreview(PreviewSeed seed) : UiPreview
{
    // The capture is taken on the twentieth frame, so a moment starts just after it.
    private const int MomentFrame = 21;
    private const ulong First = 1UL;

    private int _frame;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Mail is not MailSession mail)
        {
            return null;
        }

        if (_frame++ == 0)
        {
            _ = mail.TryOpen();
        }

        MailViewState view = seed.Hud.MailWindow.View;
        bool claimed = seed.Argument == "claim" && _frame > MomentFrame;
        this.Push(mail, claimed);
        view.Tab = seed.Argument == "write" ? MailTab.Write : MailTab.Inbox;
        if (seed.Argument == "claim")
        {
            view.Selected = First;
            if (_frame == MomentFrame && mail.Active is { Letters.Count: > 0 } before)
            {
                view.Moments.Claim(before.Letters[0]);
            }
        }
        else if (seed.Argument == "opening" && _frame >= MomentFrame)
        {
            view.Selected = First;
            if (_frame == MomentFrame)
            {
                view.Moments.Open(First);
            }
        }

        view.Touch();
        return null;
    }

    private void Push(MailSession mail, bool claimed)
    {
        int count = seed.Argument == "empty" ? 0 : 5;
        ulong[] ids = [1, 2, 3, 4, 5];
        byte[] flags = [0, 0, 1, 1, 1];
        string[] senders = ["bartholomewvale", "linhlan", "thanhphong", string.Empty, "minhquan"];
        string[] texts =
        [
            "Gửi bạn ít đồ rèn, chúc đi săn may mắn! Hẹn gặp ở làng bên sông tối nay nhé, mình còn giữ cho bạn mấy viên đá.",
            "Tối nay đi hầm ngục không?",
            "Cảm ơn bạn đã giúp.",
            "Hàng của bạn đã hết hạn.",
            "Trả bạn tiền thuốc.",
        ];
        long[] gold = [claimed ? 0 : 500, 0, 0, 0, 250];
        int[] seconds = [29 * 86400, 27 * 86400, 12 * 86400, 2 * 86400, 5 * 3600];
        byte[] items = [(byte)(claimed ? 0 : 3), 0, 0, 1, 0];
        ushort[] itemIds = claimed ? [4] : [(ushort)StarterGameCatalog.IronSword, 4, 5, 4];
        int[] quantities = claimed ? [12] : [1, 40, 12, 12];
        byte[] levels = claimed ? [0] : [8, 0, 0, 0];
        using ListMailReply page = new()
        {
            Total = (ushort)count,
            Unread = (ushort)Math.Min(count, 2),
            Postage = 20,
            PostagePerItem = 30,
            GoldPercent = 2,
            MaxGold = 100_000,
            Letters =
            [
                .. Enumerable.Range(0, count).Select(i => new MailLetterWire
                {
                    MailId = ids[i],
                    IsRead = (flags[i] & 1) != 0,
                    IsReturned = (flags[i] & 2) != 0,
                    SenderName = senders[i],
                    Text = texts[i],
                    Gold = gold[i],
                    SecondsLeft = seconds[i],
                    Items =
                    [
                        .. Enumerable.Range(items.Take(i).Sum(static n => n), items[i]).Select(k => new ItemStackWire
                        {
                            ItemId = itemIds[k],
                            Quantity = quantities[k],
                            UpgradeLevel = levels[k],
                        }),
                    ],
                }),
            ],
        };
        mail.OnPage(page);
    }
}
