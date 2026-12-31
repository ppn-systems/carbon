// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using NSubstitute.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a press, Enter, the wheel and a drag do on the page of the player's guild, as before its parts were split
/// (prompt 319). Controls are found through Tab and named by what a press on them does, so the answers hold when the page
/// moves them.
/// </summary>
public sealed class SocialGuildRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const string Self = "Me";

    private static readonly string[] s_others = ["Bao", "Cid", "Linh", "Mai", "Tuan", "Dax", "Eve", "Long"];

    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly WindowRecordStage _stage;

    public SocialGuildRecordTests() => _stage = new WindowRecordStage(arrange: world => world.Social = _social);

    public void Dispose() => _stage.Dispose();

    private SocialWindow Window => _stage.Hud.SocialWindow;

    [Theory]
    [InlineData(GuildRank.Leader,
        "close focus:invite focus:search filter:Online nothing chat edit:notice confirm:DisbandGuild:Knights "
        + "choose:Bao choose:Cid choose:Linh choose:Mai whisper:Cid party:Cid request:Promote:Cid confirm:TransferLeader:Cid "
        + "confirm:KickMember:Cid tab:Friends tab:Guild tab:Invites tab:Blocked")]
    [InlineData(GuildRank.Officer,
        "close focus:invite focus:search filter:Online nothing chat edit:notice confirm:LeaveGuild:Knights "
        + "choose:Bao choose:Cid choose:Linh choose:Mai whisper:Cid party:Cid confirm:KickMember:Cid tab:Friends tab:Guild "
        + "tab:Invites tab:Blocked")]
    [InlineData(GuildRank.Member,
        "close focus:search filter:Online nothing chat confirm:LeaveGuild:Knights choose:Bao choose:Cid choose:Linh choose:Mai "
        + "whisper:Cid party:Cid tab:Friends tab:Guild tab:Invites tab:Blocked")]
    public void EveryControl_DoesWhatItDid(GuildRank rank, string recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        this.Guild(rank);
        List<Vector2> stops = this.Stops();

        string[] answers = [.. stops.Select(this.Press).Distinct(StringComparer.Ordinal)];

        // The first rows of the list; a taller list adds rows and nothing else.
        answers.Where(static a => !a.StartsWith("choose:", StringComparison.Ordinal) || IsOneOfTheFirstRows(a))
            .Should().BeEquivalentTo(recorded.Split(' '));
    }

    [Fact]
    public void Wheel_OverTheRows_MovesTheListByOne_AndChoosesNothing()
    {
        this.Guild(GuildRank.Leader);
        this.Fresh(keepScroll: false);
        Vector2 firstRow = this.RowStops()[0];

        _ = this.Window.HandleWheel(_stage.World, new HudWindowInput(firstRow, Width, Height), 1);
        this.Draw();

        this.Window.State.SelectedMemberName.Should().Be("Cid");
        this.Press(this.RowStops()[0], keepScroll: true).Should().Be("choose:Bao", "the own row left the top");
    }

    [Fact]
    public void Drag_OfTheListBar_ShowsTheLastMember()
    {
        this.Guild(GuildRank.Leader);
        this.Fresh(keepScroll: false);
        List<Vector2> rows = this.RowStops();
        RectangleF first = this.Stop(rows[0]);
        Vector2 top = new(first.Right + 4f + (UiScrollBar.Width * 0.5f), first.Y + 2f);

        _ = this.Window.HandlePointer(_stage.World, new HudWindowInput(top, Width, Height, LeftPressed: true));
        this.Window.HandleDrag(_stage.World, new HudWindowInput(new Vector2(top.X, Height), Width, Height, LeftHeld: true));
        this.Draw();

        this.Press(this.RowStops()[^1], keepScroll: true).Should().Be($"choose:{s_others[^1]}");
    }

    [Theory]
    [InlineData("invite", "request:Invite:Zed")]
    [InlineData("notice", "request:SetNotice:Meet at noon")]
    [InlineData("search", "nothing")]
    public void Enter_InAField_SendsWhatItsButtonSends(string field, string recorded)
    {
        this.Guild(GuildRank.Leader);
        this.Fresh(keepScroll: false);
        SocialModalState state = this.Window.State;
        TextFieldBuffer input = field switch
        {
            "invite" => state.InviteMemberInput,
            "notice" => state.NoticeInput,
            _ => state.MemberSearchInput,
        };
        state.IsEditingNotice = field == "notice";
        input.SetText(field == "notice" ? "Meet at noon" : "Zed");
        state.FocusInput(input);
        this.ForgetRequests();
        this.TakeRequests();

        this.Window.HandleConfirm(_stage.World, new HudWindowInput(default, Width, Height, Confirm: true));

        (this.Requests() ?? "nothing").Should().Be(recorded);
    }

    private static bool IsOneOfTheFirstRows(string answer) =>
        answer is "choose:Bao" or "choose:Cid" or "choose:Linh" or "choose:Mai";

    private void Guild(GuildRank rank)
    {
        GuildMemberEntry[] roster =
        [
            new(Self, rank, Online: true),
            .. s_others.Select((name, i) => new GuildMemberEntry(
                name, i == 0 ? GuildRank.Officer : GuildRank.Member, Online: i < 2)),
        ];
        _social.Snapshot.Returns(SocialSnapshot.Empty with
        {
            GuildName = "Knights",
            GuildTag = "KN",
            MyRank = rank,
            Members = roster,
            GuildNotice = "Hello",
        });
    }

    // A window just opened on the guild, with Cid chosen.
    private void Fresh(bool keepScroll)
    {
        SocialModalState state = this.Window.State;
        if (!keepScroll || !this.Window.IsOpen)
        {
            this.Window.Registry.Close(this.Window);
            state.GuildOnlineOnly = false;
            state.MemberSearchInput.Clear();
            state.InviteMemberInput.Clear();
            this.Window.Open(SocialTab.Guild);
        }

        state.SelectTab(SocialTab.Guild);
        state.SelectedMemberName = keepScroll ? string.Empty : "Cid";
        state.PendingPartyInvite = string.Empty;
        _stage.State.Chat.InputLine.Cancel();
        this.ForgetRequests();
        this.Draw();
    }

    private void Draw()
    {
        this.Window.Update(_social, Self, 0f);
        _stage.Draw(this.Window, Width, Height);
    }

    private HudFocusTargets Targets()
    {
        HudFocusTargets targets = new();
        this.Window.CollectFocus(targets, _stage.World, Width, Height);
        return targets;
    }

    private List<Vector2> Stops()
    {
        this.Fresh(keepScroll: false);
        HudFocusTargets targets = this.Targets();
        return [.. Enumerable.Range(0, targets.Count).Select(i => WindowRecordStage.Middle(targets[i]))];
    }

    // The stops that choose a member, from the top of the list down.
    private List<Vector2> RowStops()
    {
        HudFocusTargets targets = this.Targets();
        float tall = SocialList.RowHeight;
        return
        [
            .. Enumerable.Range(0, targets.Count).Select(i => targets[i])
                .Where(r => r.Height == tall)
                .OrderBy(static r => r.Y)
                .Select(static r => WindowRecordStage.Middle(r)),
        ];
    }

    private RectangleF Stop(Vector2 middle)
    {
        HudFocusTargets targets = this.Targets();
        return Enumerable.Range(0, targets.Count).Select(i => targets[i]).First(r => r.Contains(middle));
    }

    private string Press(Vector2 at) => this.Press(at, keepScroll: false);

    // What a press does, told apart from the fresh page.
    private string Press(Vector2 at, bool keepScroll)
    {
        this.Fresh(keepScroll);
        SocialModalState state = this.Window.State;
        this.TakeRequests();
        this.ForgetRequests();

        _ = this.Window.HandlePointer(_stage.World, new HudWindowInput(at, Width, Height, LeftPressed: true));

        if (!this.Window.IsOpen)
        {
            return _stage.State.Chat.InputLine.IsTyping
                ? _stage.State.Chat.Address.Channel == ChatChannel.Whisper
                    ? $"whisper:{_stage.State.Chat.Address.WhisperTarget}"
                    : "chat"
                : "close";
        }

        return this.Requests()
            ?? (state.HasConfirmDialog ? $"confirm:{state.ConfirmKind}:{state.ConfirmTarget}"
            : state.PendingPartyInvite.Length > 0 ? $"party:{state.PendingPartyInvite}"
            : state.ActiveTab != SocialTab.Guild ? $"tab:{state.ActiveTab}"
            : state.GuildOnlineOnly ? "filter:Online"
            : state.IsEditingNotice ? "edit:notice"
            : state.MemberSearchInput.IsFocused ? "focus:search"
            : state.InviteMemberInput.IsFocused ? "focus:invite"
            : state.SelectedMemberName != (keepScroll ? string.Empty : "Cid") ? $"choose:{state.SelectedMemberName}"
            : this.IsTabOfTheGuild(at) ? "tab:Guild"
            : keepScroll ? "nothing"
            : this.IsTheChosenRow(at) ? "choose:Cid"
            : "nothing");
    }

    private bool IsTabOfTheGuild(Vector2 at)
    {
        RectangleF window = SocialModalLayout.WindowRect(Width, Height);
        return SocialModalLayout.TabRect(in window, SocialTab.Guild).Contains(at);
    }

    private bool IsTheChosenRow(Vector2 at)
    {
        List<Vector2> rows = this.RowStops();
        return rows.Count > 2 && Vector2.Distance(rows[2], at) < 1f;
    }

    private void ForgetRequests()
    {
        _social.GuildRequests.ClearReceivedCalls();
        _social.MembershipRequests.ClearReceivedCalls();
        _social.ApplicationRequests.ClearReceivedCalls();
    }

    private void TakeRequests()
    {
        _social.GuildRequests.ReturnsForAll(true);
        _social.MembershipRequests.ReturnsForAll(true);
        _social.ApplicationRequests.ReturnsForAll(true);
    }

    // The record was taken in these words.
    private static string Word(string method) => method switch
    {
        nameof(IGuildRequests.TryFound) => "Create",
        nameof(IGuildMembershipRequests.TryHandOverLead) => "TransferLeader",
        _ => method[3..],
    };

    private string? Requests()
    {
        string[] sent =
        [
            .. _social.GuildRequests.ReceivedCalls()
                .Concat(_social.MembershipRequests.ReceivedCalls())
                .Concat(_social.ApplicationRequests.ReceivedCalls())
                .Select(static c => "request:" + string.Join(':', c.GetArguments().Select(static a => a?.ToString()).Where(static a => !string.IsNullOrEmpty(a)).Prepend(Word(c.GetMethodInfo().Name)))),
        ];
        return sent.Length == 0 ? null : string.Join(' ', sent);
    }
}
