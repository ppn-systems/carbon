// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Gems;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A button or row that has turned into something else under the pointer takes no click for a moment.</summary>
public sealed class ChangedControlTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // The second half of a double click, and a press that is certainly a new one.
    private const float SoonSeconds = 0.1f;
    private const float LaterSeconds = 0.5f;

    private readonly SubstituteWorldSession _world = new();
    private readonly ForgeAnvilModalWidget _forge;
    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly IChatSession _chatSession = Substitute.For<IChatSession>();
    private readonly SocialModalState _state = new(static () => { });
    private readonly ChatPanelState _chat = new();
    private readonly SocialModalWidget _widget;
    private readonly RectangleF _content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(Width, Height));

    public ChangedControlTests()
    {
        _widget = new SocialModalWidget(_state);
        _forge = new ForgeAnvilModalWidget(_world, _world, new ItemCardFactory(_world, _world));
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void GemButton_WhenTheGemWasSet_DoesNotTakeItOutOnTheSecondHalfOfADoubleClick()
    {
        SyncedItemCatalog items = new();
        _world.Inner.Items.Returns(items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => items.Rules.Gems.GetSocketCount((uint)i) > 0);
        Gem gem = new(1);
        _world.Inventory[0] = new ItemSlot(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        _world.Inventory[1] = new ItemSlot(items.Rules.Gems.ItemOf(gem), 1);
        _forge.SocketMode = true;
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _ = _forge.Click(Centre(ForgeAnvilLayout.GetGearCellRect(ox, oy, 0)), Width, Height);
        _ = this.ClickForge(SocketLayout.KindRect(ox, oy, gem.Kind));
        _forge.Update(LaterSeconds);
        this.ClickForge(ForgeAnvilLayout.GetForgeButtonRect(ox, oy))!.Action.Should().Be(SocketAction.Insert);

        _world.Inventory[0] = new ItemSlot(piece, 1, Sockets: default(ItemSockets).With(0, gem));
        _world.Inventory[1] = ItemSlot.Empty;
        _forge.Update(SoonSeconds);

        this.ClickForge(ForgeAnvilLayout.GetForgeButtonRect(ox, oy)).Should().BeNull("the button says remove only since a moment");

        _forge.Update(LaterSeconds);
        this.ClickForge(ForgeAnvilLayout.GetForgeButtonRect(ox, oy))!.Action.Should().Be(SocketAction.Remove);
    }

    [Fact]
    public void ApplyButton_WhenTheApplicationWentIn_DoesNotCancelItOnTheSecondHalfOfADoubleClick()
    {
        SocialSnapshot before = SocialSnapshot.Empty with
        {
            Directory = new GuildDirectorySnapshot(
                0, 1, 1, GuildDirectorySort.Rank, [new GuildDirectoryEntry(1, "Knights", "KN", "Ann", 1, 1, 50, 1UL, 1UL, 0L, string.Empty)], []),
        };
        this.Open(SocialTab.Guild, before);
        Vector2 apply = Centre(GuildDirectoryLayout.For(BrowserLayout.For(in _content).Body).Apply);
        this.ClickSocial(apply);

        this.Arrives(before with { Directory = before.DirectoryOrEmpty with { AppliedGuildTags = ["KN"] } }, SoonSeconds);
        this.ClickSocial(apply);

        _ = _social.ApplicationRequests.Received(1).TryApply("KN");
        _ = _social.ApplicationRequests.DidNotReceive().TryCancelApplication("KN");

        _widget.Update(_social, _chat, "Me", LaterSeconds, _chatSession);
        this.ClickSocial(apply);
        _ = _social.ApplicationRequests.Received(1).TryCancelApplication("KN");
    }

    [Fact]
    public void Invitation_WhenTheRowAboveWasAnswered_IsNotAnsweredByTheNextPress()
    {
        _chat.Add(Invite(1U, "Lan"));
        _chat.Add(Invite(2U, "Minh"));
        this.Open(SocialTab.Invites, SocialSnapshot.Empty);
        Vector2 accept = AcceptOfFirstRow(InvitesLayout.For(in _content).Offers);
        this.ClickSocial(accept);

        // The other offer now stands where the answered one stood.
        _widget.Update(_social, _chat, "Me", SoonSeconds, _chatSession);
        this.ClickSocial(accept);

        _ = _chatSession.Received(1).TryAnswer(2U, true);
        _ = _chatSession.DidNotReceive().TryAnswer(1U, Arg.Any<bool>());

        _widget.Update(_social, _chat, "Me", LaterSeconds, _chatSession);
        this.ClickSocial(accept);
        _ = _chatSession.Received(1).TryAnswer(1U, true);
    }

    [Fact]
    public void GuildApplication_WhenTheRowAboveLeft_IsNotAnsweredByTheNextPress()
    {
        SocialSnapshot guild = SocialSnapshot.Empty with
        {
            GuildName = "Knights",
            GuildTag = "KN",
            MyRank = GuildRank.Leader,
            GuildApplications = [new GuildApplicationEntry("Lan", 1UL, 1, true, 0L), new GuildApplicationEntry("Minh", 1UL, 1, true, 0L)],
        };
        this.Open(SocialTab.Invites, guild);
        Vector2 accept = AcceptOfFirstRow(InvitesLayout.For(in _content).Applications);
        this.ClickSocial(accept);

        this.Arrives(guild with { GuildApplications = [new GuildApplicationEntry("Minh", 1UL, 1, true, 0L)] }, SoonSeconds);
        this.ClickSocial(accept);

        _ = _social.ApplicationRequests.Received(1).TryAcceptApplication("Lan");
        _ = _social.ApplicationRequests.DidNotReceive().TryAcceptApplication("Minh");
    }

    [Fact]
    public void ForgeWindow_LooksAtTheSocketsOnlyWhileItIsOpen()
    {
        SyncedItemCatalog items = new();
        _world.Inner.Items.Returns(items);
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => items.Rules.Gems.GetSocketCount((uint)i) > 0);
        _world.Inventory[0] = new ItemSlot(piece, 1);
        _world.Inventory[1] = new ItemSlot(items.Rules.Gems.ItemOf(new Gem(1)), 1);
        HudUiState state = new();
        using HudOverlayRenderer hud = new(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        hud.ForgeWindow.SocketMode = true;
        _world.Inner.ClearReceivedCalls();

        hud.ForgeWindow.Step(LaterSeconds);
        _ = _world.Inner.DidNotReceive().Items;

        hud.State.Windows.Open(hud.ForgeWindow);
        hud.ForgeWindow.Step(LaterSeconds);
        _ = _world.Inner.Received().Items;
    }

    private static ChatLine Invite(uint id, string from) =>
        new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendInvite, NoticeId = id, Args = [from] };

    private static Vector2 AcceptOfFirstRow(RectangleF list)
    {
        RectangleF row = new(list.X, list.Y, list.Width, SocialList.RowHeight);
        return Centre(InvitesLayout.Answers(in row).Accept);
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private SocketRequest? ClickForge(RectangleF rect) => _forge.Click(Centre(rect), Width, Height) as SocketRequest;

    private void Open(SocialTab tab, SocialSnapshot snapshot)
    {
        _social.Snapshot.Returns(snapshot);
        _social.GetGuildTag(Arg.Any<string>()).Returns(string.Empty);
        _state.OnOpened(tab);
        _widget.Update(_social, _chat, "Me", LaterSeconds, _chatSession);
    }

    private void Arrives(SocialSnapshot snapshot, float after)
    {
        _social.Snapshot.Returns(snapshot);
        _widget.Update(_social, _chat, "Me", after, _chatSession);
    }

    private void ClickSocial(Vector2 at) => _ = _widget.HandleClick(_social, _chat, at, Width, Height, _chatSession);
}
