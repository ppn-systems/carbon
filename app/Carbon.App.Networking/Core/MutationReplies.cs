// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;

namespace Carbon.App.Networking.Core;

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

    public static readonly Func<MutationResult, bool> DigTreasure = static r => r.RequestOpCode == AdventureOpCode.DigTreasure;
    public static readonly Func<MutationResult, bool> AbandonTreasureHunt = static r => r.RequestOpCode == AdventureOpCode.AbandonTreasureHunt;

    public static readonly Func<MutationResult, bool> SetGem = static r => r.RequestOpCode == ItemOpCode.SetGem;
    public static readonly Func<MutationResult, bool> RemoveGem = static r => r.RequestOpCode == ItemOpCode.RemoveGem;
    public static readonly Func<MutationResult, bool> CutGem = static r => r.RequestOpCode == ItemOpCode.CutGem;
    public static readonly Func<MutationResult, bool> CombineGems = static r => r.RequestOpCode == ItemOpCode.CombineGems;
    public static readonly Func<MutationResult, bool> CombineAllGems = static r => r.RequestOpCode == ItemOpCode.CombineAllGems;

    public static readonly Func<MutationResult, bool> PlantCrop = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.PlantCrop;
    public static readonly Func<MutationResult, bool> WaterPlot = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.WaterPlot;
    public static readonly Func<MutationResult, bool> HarvestPlot = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.HarvestPlot;
    public static readonly Func<MutationResult, bool> ClearPlot = static r => r.RequestOpCode == Carbon.Contracts.Maps.MapOpCode.ClearPlot;

    public static readonly Func<MutationResult, bool> AcceptQuest = static r => r.RequestOpCode == AdventureOpCode.AcceptQuest;
    public static readonly Func<MutationResult, bool> TurnInQuest = static r => r.RequestOpCode == AdventureOpCode.TurnInQuest;
    public static readonly Func<MutationResult, bool> TrackQuest = static r => r.RequestOpCode == AdventureOpCode.TrackQuest;
    public static readonly Func<MutationResult, bool> SkipQuest = static r => r.RequestOpCode == AdventureOpCode.SkipQuest;

    /// <summary>Matches the reply to <c>ReelFishingLine</c>.</summary>
    public static readonly Func<MutationResult, bool> ReelFishingLine = static r => r.RequestOpCode == AdventureOpCode.ReelFishingLine;

    /// <summary>Matches the reply to <c>PlayFishFight</c>.</summary>
    public static readonly Func<MutationResult, bool> PlayFishFight = static r => r.RequestOpCode == AdventureOpCode.PlayFishFight;

    /// <summary>Matches the reply to <c>RevokeRememberToken</c>.</summary>
    public static readonly Func<MutationResult, bool> RevokeRememberToken = static r => r.RequestOpCode == IdentityOpCode.RevokeRememberToken;
}
