// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What every click of the mail window asks of the server, taken before the window was redrawn (prompt 334).</summary>
[Collection("GameText")]
public sealed class MailRequestRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const uint Wood = 4U;

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public MailRequestRecordTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _hud = new HudOverlayRenderer(
            Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState(),
            time: _clock);
        _session.Inventory[PlayerInventoryLayout.HotbarCount] = new ItemSlot(Wood, 4);
    }

    private MailWindow Window => _hud.MailWindow;

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Inbox_AsksWhatItAsked()
    {
        this.Show(total: 20, Letter(1UL, read: false, gold: 50L), Letter(2UL, read: true, gold: 0L));
        MailLayout layout = MailLayout.For(Width, Height);

        this.Click(layout.Letter(0)).Should().Be("TryRead(1)");
        this.Click(layout.Claim).Should().Be("TryClaim(1)");
        this.Click(layout.Letter(1)).Should().BeEmpty();
        this.Click(layout.Delete).Should().Be("TryDelete(2)");
        this.Click(layout.Reply).Should().BeEmpty();
        this.Window.View.Tab.Should().Be(MailTab.Write);
        this.Window.View.Recipient.Text.Should().Be("Ann");
        this.Window.View.Tab = MailTab.Inbox;
        this.Click(UiPagerNext(layout)).Should().Be("TryPage(1)");
        this.Wheel(1).Should().Be("TryPage(1)");
    }

    [Fact]
    public void Writing_AsksOnTheSecondClickOfSend()
    {
        this.Show(total: 0);
        this.Window.View.Tab = MailTab.Write;
        MailLayout layout = MailLayout.For(Width, Height);

        this.Click(layout.Bag.SlotRect(PlayerInventoryLayout.HotbarCount)).Should().BeEmpty();
        this.Window.View.HasAttachments.Should().BeTrue();
        this.Click(layout.Send).Should().BeEmpty("there is no recipient");
        this.Window.View.Recipient.SetText("Bob");
        this.Window.View.Message.SetText("hi");
        this.Click(layout.Send).Should().BeEmpty("the first click asks");
        this.Click(layout.Send).Should().Be("TrySend(Bob,hi,0,1)");
        this.Click(layout.Attached.SlotRect(0)).Should().BeEmpty();
        this.Window.View.HasAttachments.Should().BeFalse();
    }

    private static RectangleF UiPagerNext(MailLayout layout) => Carbon.Desktop.Ui.Controls.UiPager.NextRect(layout.Pager);

    private static MailEntry Letter(ulong id, bool read, long gold) => new(id, read, false, "Ann", "hi", gold, 3_600, []);

    private void Show(int total, params MailEntry[] letters)
    {
        this.Window.Show(new MailContents(0, total, letters, 20L, 30L, 2, 100_000L));
        this.Window.Follow(_session, 0f);
        _session.Inner.Mail.ClearReceivedCalls();
    }

    private string Click(RectangleF drawn)
    {
        _clock.Advance(TimeSpan.FromSeconds(0.5));
        this.Window.HandleInput(_session, new HudWindowInput(drawn.Center, Width, Height, LeftPressed: true));
        return this.Asked();
    }

    private string Wheel(int step)
    {
        this.Window.HandleInput(_session, new HudWindowInput(new Vector2(Width * 0.5f, Height * 0.5f), Width, Height, Wheel: step));
        return this.Asked();
    }

    private string Asked()
    {
        string asked = string.Join(' ', _session.Inner.Mail.ReceivedCalls()
            .Where(static c => c.GetMethodInfo().Name is "TryRead" or "TryClaim" or "TryDelete" or "TryPage" or "TrySend" or "Close")
            .Select(static c => c.GetMethodInfo().Name + "(" + string.Join(',', c.GetArguments().Select(Said)) + ")"));
        _session.Inner.Mail.ClearReceivedCalls();
        return asked;
    }

    private static string Said(object? argument) => argument is MailDraft draft
        ? $"{draft.Recipient},{draft.Text},{draft.Gold},{draft.BagSlots.Count}"
        : Convert.ToString(argument, System.Globalization.CultureInfo.InvariantCulture)!;
}
