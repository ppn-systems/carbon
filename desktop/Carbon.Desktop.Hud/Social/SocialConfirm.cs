// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Social;

/// <summary>What the social window asks before it destroys or hands over something, and what a yes sends.</summary>
internal sealed class SocialConfirm
{
    private readonly CachedText _body = new();

    public static UiButtonKind ConfirmKind(SocialConfirmKind kind) =>
        kind == SocialConfirmKind.TransferLeader ? UiButtonKind.Primary : UiButtonKind.Danger;

    public static void Send(ISocialSession social, SocialConfirmKind kind, string target)
    {
        ArgumentNullException.ThrowIfNull(social);
        switch (kind)
        {
            case SocialConfirmKind.RemoveFriend:
                _ = social.TryFriend(FriendAction.Remove, target);
                break;
            case SocialConfirmKind.KickMember:
                _ = social.TryGuild(GuildAction.Kick, target);
                break;
            case SocialConfirmKind.TransferLeader:
                _ = social.TryGuild(GuildAction.TransferLeader, target);
                break;
            case SocialConfirmKind.LeaveGuild:
                _ = social.TryGuild(GuildAction.Leave, string.Empty);
                break;
            case SocialConfirmKind.DisbandGuild:
                _ = social.TryGuild(GuildAction.Disband, string.Empty);
                break;
            case SocialConfirmKind.None:
            default:
                break;
        }
    }

    public UiDialogContent Content(SocialConfirmKind kind, string target)
    {
        (string title, string body, string confirm) = this.Words(kind, target);
        return new UiDialogContent(
            title, string.Empty, UiPalette.TextPrimary, body, confirm, GameText.Get("social.confirm.cancel"), ConfirmKind(kind));
    }

    private (string Title, string Body, string Confirm) Words(SocialConfirmKind kind, string target) => kind switch
    {
        SocialConfirmKind.RemoveFriend => (
            GameText.Get("social.confirm.remove_friend.title"),
            _body.Format("social.confirm.remove_friend.body", new TextArg("name", target)),
            GameText.Get("social.action.remove_friend")),
        SocialConfirmKind.KickMember => (
            GameText.Get("social.confirm.kick.title"),
            _body.Format("social.confirm.kick.body", new TextArg("name", target)),
            GameText.Get("social.action.kick")),
        SocialConfirmKind.TransferLeader => (
            GameText.Get("social.confirm.transfer.title"),
            _body.Format("social.confirm.transfer.body", new TextArg("name", target)),
            GameText.Get("social.action.make_leader")),
        SocialConfirmKind.LeaveGuild => (
            GameText.Get("social.confirm.leave.title"),
            GameText.Get("social.confirm.leave.body"),
            GameText.Get("social.guild.leave")),
        SocialConfirmKind.DisbandGuild => (
            GameText.Get("social.confirm.disband.title"),
            GameText.Get("social.confirm.disband.body"),
            GameText.Get("social.guild.disband")),
        SocialConfirmKind.None or _ => (string.Empty, string.Empty, string.Empty),
    };
}
