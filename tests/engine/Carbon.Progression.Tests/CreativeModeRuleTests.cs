// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Progression.Modes;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>Who may be creative (ADR-078).</summary>
public sealed class CreativeModeRuleTests
{
    private const CharacterTraits Fresh = CharacterTraits.None;
    private const CharacterTraits Old = CharacterTraits.StarterLoadoutGranted;
    private const CharacterTraits Creative = Old | CharacterTraits.CreativeMode;
    private const CharacterTraits Flying = Creative | CharacterTraits.CreativeFlying;

    // singleplayer, cheats allowed, the world's mode, role allows, saved traits -> creative, flying
    [Theory]
    [InlineData(true, false, GameMode.Survival, true, Flying, false, false)]
    [InlineData(true, false, GameMode.Creative, true, Old, true, false)]
    [InlineData(true, false, GameMode.Creative, false, Old | CharacterTraits.CreativeFlying, true, true)]
    [InlineData(true, true, GameMode.Creative, true, Fresh, true, false)]
    [InlineData(true, true, GameMode.Creative, true, CharacterTraits.CreativeFlying, true, false)]
    [InlineData(true, true, GameMode.Creative, true, Old, false, false)]
    [InlineData(true, true, GameMode.Creative, true, Flying, true, true)]
    [InlineData(true, true, GameMode.Survival, true, Fresh, false, false)]
    [InlineData(true, true, GameMode.Survival, false, CharacterTraits.CreativeMode, true, false)]
    [InlineData(true, true, GameMode.Survival, true, Old | CharacterTraits.CreativeFlying, false, false)]
    [InlineData(false, true, GameMode.Creative, true, Fresh, false, false)]
    [InlineData(false, false, GameMode.Survival, true, Creative, true, false)]
    [InlineData(false, false, GameMode.Survival, true, Flying, true, true)]
    [InlineData(false, true, GameMode.Creative, true, Old | CharacterTraits.CreativeFlying, false, false)]
    [InlineData(false, true, GameMode.Creative, false, Flying, false, false)]
    public void OnEntry_Decides(
        bool singleplayer, bool cheats, GameMode mode, bool roleAllows, CharacterTraits saved, bool creative, bool flying) =>
        CreativeModeRule.OnEntry(singleplayer, cheats, mode, roleAllows, saved).Should().Be(new CreativeStanding(creative, flying));

    // cheats, mode, requested -> kind, creative, keeps flight, ends god mode
    [Theory]
    [InlineData(false, GameMode.Survival, GameMode.Creative, CreativeChangeKind.Forbidden, false, false, false)]
    [InlineData(false, GameMode.Creative, GameMode.Survival, CreativeChangeKind.Forbidden, false, false, false)]
    [InlineData(false, GameMode.Survival, null, CreativeChangeKind.Apply, false, true, true)]
    [InlineData(false, GameMode.Creative, null, CreativeChangeKind.Apply, true, true, true)]
    [InlineData(false, GameMode.Creative, GameMode.Creative, CreativeChangeKind.Apply, true, true, true)]
    [InlineData(true, GameMode.Survival, null, CreativeChangeKind.Unchanged, false, false, false)]
    [InlineData(true, GameMode.Survival, GameMode.Creative, CreativeChangeKind.Apply, true, false, false)]
    [InlineData(true, GameMode.Creative, GameMode.Survival, CreativeChangeKind.Apply, false, false, false)]
    public void OnChange_Decides(
        bool cheats, GameMode mode, GameMode? requested, CreativeChangeKind kind, bool creative, bool keepsFlight, bool endsGod) =>
        CreativeModeRule.OnChange(cheats, mode, requested).Should().Be(new CreativeChange(kind, creative, keepsFlight, endsGod));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void OnSwitch_KeepsFlightOnlyForWhoStaysCreative(bool creative, bool wasFlying, bool flying) =>
        CreativeModeRule.OnSwitch(creative, wasFlying).Should().Be(new CreativeStanding(creative, flying));

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    public void StandingOf_FliesOnlyACreativeFlyerWhoKeepsFlight(bool creative, bool keepsFlight, bool wasFlying, bool flying) =>
        new CreativeChange(CreativeChangeKind.Apply, creative, keepsFlight, false).StandingOf(wasFlying)
            .Should().Be(new CreativeStanding(creative, flying));

    // ADR-203 D4: a guest stands as the world's mode says, whatever its own cheats or the owner's say.
    [Theory]
    [InlineData(GameMode.Creative, false, true, false)]
    [InlineData(GameMode.Creative, true, true, true)]
    [InlineData(GameMode.Survival, false, false, false)]
    [InlineData(GameMode.Survival, true, false, false)]
    public void OfGuest_FollowsTheWorldsMode(GameMode mode, bool wasFlying, bool creative, bool flying) =>
        CreativeModeRule.OfGuest(mode, wasFlying).Should().Be(new CreativeStanding(creative, flying));
}
