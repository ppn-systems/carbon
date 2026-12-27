// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.Desktop.Tests;

/// <summary>Writes down what the chat asks beyond the chat session.</summary>
internal sealed class RecordingChatActions(List<string> effects) : IChatActions
{
    public List<string> Effects { get; } = effects;

    public void Friend(FriendAction action, string name) => this.Effects.Add($"friend {action} {name}");

    public void FoundGuild(string name, string tag) => this.Effects.Add($"guild {GuildAction.Create} '' '{name}' '{tag}'");

    public void InviteToGuild(string name) => this.Effects.Add($"guild {GuildAction.Invite} '{name}' '' ''");

    public void LeaveGuild() => this.Effects.Add($"guild {GuildAction.Leave} '' '' ''");

    public void Duel(string name) => this.Effects.Add($"duel {name}");

    public void War(string tag) => this.Effects.Add($"war {tag}");

    public void Party(PartyAction action, string name) => this.Effects.Add($"party {action} '{name}'");

    public void Trade(ulong networkId) => this.Effects.Add($"trade {networkId}");
}
