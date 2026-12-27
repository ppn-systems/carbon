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
    /// <summary>Matches the reply to <c>CreateCharacter</c>.</summary>
    public static readonly Func<MutationResult, bool> CreateCharacter = static r => r.RequestOpCode == IdentityOpCode.CreateCharacter;

    /// <summary>Matches the reply to <c>SignOut</c>.</summary>
    public static readonly Func<MutationResult, bool> SignOut = static r => r.RequestOpCode == IdentityOpCode.SignOut;

    /// <summary>Matches the reply to <c>RespawnCharacter</c>.</summary>
    public static readonly Func<MutationResult, bool> RespawnCharacter = static r => r.RequestOpCode == EntityOpCode.RespawnCharacter;

    /// <summary>Matches the reply to <c>CastFishingRod</c>.</summary>
    public static readonly Func<MutationResult, bool> CastFishingRod = static r => r.RequestOpCode == AdventureOpCode.CastFishingRod;

    /// <summary>Matches the reply to <c>ExchangeSeasonTokens</c>.</summary>
    public static readonly Func<MutationResult, bool> ExchangeSeasonTokens = static r => r.RequestOpCode == AdventureOpCode.ExchangeSeasonTokens;

    /// <summary>Matches the reply to <c>TreasureDig</c>.</summary>
    public static readonly Func<MutationResult, bool> TreasureDig = static r => r.RequestOpCode == AdventureOpCode.TreasureDig;

    /// <summary>Matches the reply to <c>SocketItemRequest</c>.</summary>
    public static readonly Func<MutationResult, bool> SocketItem = static r => r.RequestOpCode == ItemOpCode.SocketItemRequest;

    /// <summary>Matches the reply to <c>FarmAction</c>.</summary>
    public static readonly Func<MutationResult, bool> FarmAction = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.FarmAction;

    /// <summary>Matches the reply to <c>QuestCommand</c>.</summary>
    public static readonly Func<MutationResult, bool> QuestCommand = static r => r.RequestOpCode == AdventureOpCode.QuestCommand;

    /// <summary>Matches the reply to <c>ReelFishingLine</c>.</summary>
    public static readonly Func<MutationResult, bool> ReelFishingLine = static r => r.RequestOpCode == AdventureOpCode.ReelFishingLine;

    /// <summary>Matches the reply to <c>RevokeRememberToken</c>.</summary>
    public static readonly Func<MutationResult, bool> RevokeRememberToken = static r => r.RequestOpCode == IdentityOpCode.RevokeRememberToken;
}
