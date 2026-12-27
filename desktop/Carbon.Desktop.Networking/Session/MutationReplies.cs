// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Reply filters for the requests the client awaits a <see cref="MutationResult"/> for. Every write handler answers
/// with a <c>MutationResult</c>, and map edits are sent without waiting, so a wait without a filter could take a map
/// edit's reply as its own. <see cref="MutationResult.RequestOpCode"/> names the request each reply answers (ADR-038).
/// </summary>
internal static class MutationReplies
{
    /// <summary>Matches the reply to <c>CharacterCreate</c>.</summary>
    public static readonly Func<MutationResult, bool> CharacterCreate = static r => r.RequestOpCode == IdentityOpCode.CharacterCreate;

    /// <summary>Matches the reply to <c>AuthLogout</c>.</summary>
    public static readonly Func<MutationResult, bool> Logout = static r => r.RequestOpCode == IdentityOpCode.Logout;

    /// <summary>Matches the reply to <c>RespawnRequest</c>.</summary>
    public static readonly Func<MutationResult, bool> Respawn = static r => r.RequestOpCode == EntityOpCode.RespawnRequest;

    /// <summary>Matches the reply to <c>FishingCast</c>.</summary>
    public static readonly Func<MutationResult, bool> FishingCast = static r => r.RequestOpCode == AdventureOpCode.FishingCast;

    /// <summary>Matches the reply to <c>SeasonExchange</c>.</summary>
    public static readonly Func<MutationResult, bool> SeasonExchange = static r => r.RequestOpCode == AdventureOpCode.SeasonExchange;

    /// <summary>Matches the reply to <c>TreasureDig</c>.</summary>
    public static readonly Func<MutationResult, bool> TreasureDig = static r => r.RequestOpCode == AdventureOpCode.TreasureDig;

    /// <summary>Matches the reply to <c>SocketItemRequest</c>.</summary>
    public static readonly Func<MutationResult, bool> SocketItem = static r => r.RequestOpCode == ItemOpCode.SocketItemRequest;

    /// <summary>Matches the reply to <c>FarmAction</c>.</summary>
    public static readonly Func<MutationResult, bool> FarmAction = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.FarmAction;

    /// <summary>Matches the reply to <c>QuestCommand</c>.</summary>
    public static readonly Func<MutationResult, bool> QuestCommand = static r => r.RequestOpCode == AdventureOpCode.QuestCommand;

    /// <summary>Matches the reply to <c>FishingReel</c>.</summary>
    public static readonly Func<MutationResult, bool> FishingReel = static r => r.RequestOpCode == AdventureOpCode.FishingReel;

    /// <summary>Matches the reply to <c>RememberTokenRevoke</c>.</summary>
    public static readonly Func<MutationResult, bool> RememberTokenRevoke = static r => r.RequestOpCode == IdentityOpCode.RememberTokenRevoke;
}
