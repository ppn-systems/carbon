// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Localization;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a line may claim before the server has answered, and the limits a line states.</summary>
[Collection("GameText")]
public sealed class PromptWordingTests
{
    [Theory]
    [InlineData("guild_war.challenge_sent")]
    [InlineData("player_trade.request_sent")]
    [InlineData("duel.invite_sent")]
    [InlineData("character.respec_sent")]
    [InlineData("creative.bag_cleared")]
    [InlineData("creative.flight_enabled")]
    [InlineData("creative.flight_disabled")]
    [InlineData("settings.gamemode_switched_creative")]
    [InlineData("settings.gamemode_switched_survival")]
    public void LineShownAsTheRequestLeaves_IsWordedAsAnAttempt(string key)
    {
        string language = GameText.Current.Language;
        try
        {
            foreach (string code in new[] { "en", "vi" })
            {
                _ = GameText.Current.SetLanguage(code);
                string line = GameText.Get(key);

                line.Should().NotBe(key);
                line.Should().Contain("...", "{0} in {1} is shown before the server answers", key, code);
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(language);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void UsernameLength_StatesTheShortestNameRegistrationTakes(string code)
    {
        string language = GameText.Current.Language;
        try
        {
            _ = GameText.Current.SetLanguage(code);

            GameText.Get("auth.username_length").Should().Contain(" " + CharacterNameRules.MinLength.ToString(CultureInfo.InvariantCulture) + " ");
        }
        finally
        {
            _ = GameText.Current.SetLanguage(language);
        }
    }
}
