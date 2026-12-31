// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The unsent letter: it survives closing the window, and an attachment lets go of a changed slot.</summary>
public sealed class MailDraftTests
{
    private const uint Wood = 4U;
    private const uint Stone = 5U;

    [Fact]
    public void Reset_KeepsTheUnsentLetter()
    {
        MailViewState view = new();
        view.Recipient.SetText("Ann");
        view.Message.SetText("hello");
        view.Toggle(3, new ItemSlot(Wood, 4));
        view.ConfirmSend = true;

        view.Reset();

        view.Recipient.Text.Should().Be("Ann");
        view.Message.Text.Should().Be("hello");
        view.Attached[0].Should().Be(3);
        view.ConfirmSend.Should().BeFalse();
    }

    [Theory]
    [InlineData(Wood, 9, true)]
    [InlineData(Stone, 4, false)]
    [InlineData(0U, 0, false)]
    public void LetGo_KeepsAPlaceOnlyWhileItsSlotHoldsTheSameItem(uint itemId, int quantity, bool stays)
    {
        MailViewState view = new();
        view.Toggle(1, new ItemSlot(Wood, 4));
        ItemSlot[] bag = new ItemSlot[2];
        bag[1] = itemId == 0U ? ItemSlot.Empty : new ItemSlot(itemId, quantity);

        view.LetGo(bag);

        view.HasAttachments.Should().Be(stays);
    }
}
