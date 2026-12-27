// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>Carries out a typed line: it goes, it stays in the input, or it is a command.</summary>
/// <param name="state">The chat.</param>
/// <param name="actions">What a command does beyond the chat session.</param>
internal sealed class ChatSubmission(ChatPanelState state, IChatActions actions)
{
    /// <summary>Takes the typed line and stops typing, unless the line stays or only switches the channel.</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance.</param>
    public void Submit(IChatSession session, long diamonds)
    {
        ArgumentNullException.ThrowIfNull(session);
        string typed = state.InputLine.Take();
        ChatAddress address = state.Address;
        ChatCommand command = ChatCommand.Parse(typed, address.Channel, address.WhisperTarget, address.TypingReplyTarget);
        if (this.Stays(in command, typed, diamonds))
        {
            return;
        }

        state.View.ToNewest();
        // A whisper is recalled with its command, so the up key cannot put its words on another channel or person.
        state.History.Record(command.Kind == ChatCommandKind.Send && command.Channel == ChatChannel.Whisper
            ? $"/w {command.TargetName} {command.Text}"
            : typed);
        this.CarryOut(session, in command);
    }

    // A line that cannot go is put back, so nothing typed is lost.
    private bool Stays(in ChatCommand command, string typed, long diamonds)
    {
        if (command.Kind == ChatCommandKind.Send && command.Channel == ChatChannel.World && state.Fee.IsBeyond(diamonds))
        {
            this.KeepOpenOn(in command);
            state.RestoreInput(typed);
            state.Fee.Flash();
            return true;
        }

        // A plain line on a whisper with nobody to send it to stays in the input, whose label says how to name someone.
        if (command.Kind == ChatCommandKind.Invalid && command.Channel == ChatChannel.Whisper && command.Text.Length > 0 && !command.Text.StartsWith('/'))
        {
            state.RestoreInput(typed);
            return true;
        }

        if (command.Kind == ChatCommandKind.Send && command.Text.Length > ChatLimits.MaxTextLength)
        {
            this.KeepOpenOn(in command);
            state.RefuseTooLong(typed);
            return true;
        }

        return false;
    }

    private void CarryOut(IChatSession session, in ChatCommand command)
    {
        switch (command.Kind)
        {
            case ChatCommandKind.Send:
                this.UseChannel(in command);
                _ = session.TrySend(command.Channel, command.TargetName, command.Text);
                break;
            case ChatCommandKind.ServerCommand:
                _ = session.TrySendCommand(command.Text);
                break;
            case ChatCommandKind.SwitchChannel:
                this.KeepOpenOn(in command);
                state.BeginTyping();
                break;
            case ChatCommandKind.Block:
            case ChatCommandKind.Unblock:
                _ = session.TrySetBlocked(command.TargetName, command.Kind == ChatCommandKind.Block);
                break;
            case ChatCommandKind.Friend:
                actions.Friend(FriendAction.Request, command.TargetName);
                break;
            case ChatCommandKind.Unfriend:
                actions.Friend(FriendAction.Remove, command.TargetName);
                break;
            case ChatCommandKind.GuildCreate:
                actions.FoundGuild(command.TargetName, command.Text);
                break;
            case ChatCommandKind.GuildInvite:
                actions.InviteToGuild(command.TargetName);
                break;
            case ChatCommandKind.GuildLeave:
                actions.LeaveGuild();
                break;
            case ChatCommandKind.Duel:
                actions.Duel(command.TargetName);
                break;
            case ChatCommandKind.GuildWar:
                actions.War(command.TargetName);
                break;
            case ChatCommandKind.PartyInvite:
                actions.Party(PartyAction.Invite, command.TargetName);
                break;
            case ChatCommandKind.PartyKick:
                actions.Party(PartyAction.Kick, command.TargetName);
                break;
            case ChatCommandKind.PartyPromote:
                actions.Party(PartyAction.Promote, command.TargetName);
                break;
            case ChatCommandKind.PartyLeave:
                actions.Party(PartyAction.Leave, string.Empty);
                break;
            case ChatCommandKind.PartyDisband:
                actions.Party(PartyAction.Disband, string.Empty);
                break;
            case ChatCommandKind.Invalid:
                state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.MessageRejected });
                break;
            case ChatCommandKind.None:
            default:
                break;
        }
    }

    private void UseChannel(in ChatCommand command)
    {
        if (command.Channel == ChatChannel.Whisper)
        {
            state.Address.WhisperTo(command.TargetName);
        }
        else
        {
            state.Address.Use(command.Channel);
        }
    }

    // The input line takes the command's channel and stays open: it leaves the Whisper tab for a public one.
    private void KeepOpenOn(in ChatCommand command)
    {
        this.UseChannel(in command);
        state.LeaveWhisperTabFor(command.Channel);
    }
}
