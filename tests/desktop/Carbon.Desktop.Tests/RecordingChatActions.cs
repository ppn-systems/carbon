// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.Desktop.Tests;

/// <summary>Writes down what the chat asks beyond the chat session.</summary>
internal sealed class RecordingChatActions(List<string> effects) : IChatActions
{
    public List<string> Effects { get; } = effects;

    public void RequestFriend(string name) => this.Effects.Add($"friend Request {name}");

    public void RemoveFriend(string name) => this.Effects.Add($"friend Remove {name}");

    public void FoundGuild(string name, string tag) => this.Effects.Add($"guild Create '' '{name}' '{tag}'");

    public void InviteToGuild(string name) => this.Effects.Add($"guild Invite '{name}' '' ''");

    public void LeaveGuild() => this.Effects.Add("guild Leave '' '' ''");

    public void Duel(string name) => this.Effects.Add($"duel {name}");

    public void War(string tag) => this.Effects.Add($"war {tag}");

    public void InviteToParty(string name) => this.Effects.Add($"party Invite '{name}'");

    public void KickFromParty(string name) => this.Effects.Add($"party Kick '{name}'");

    public void PromoteInParty(string name) => this.Effects.Add($"party Promote '{name}'");

    public void LeaveParty() => this.Effects.Add("party Leave ''");

    public void DisbandParty() => this.Effects.Add("party Disband ''");

    public void Trade(ulong networkId) => this.Effects.Add($"trade {networkId}");
}
