// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.Contracts.Identity.Passwords;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The texts of the Account page's answers (ADR-127).</summary>
[Collection("GameText")]
public sealed class AccountTextTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AccountTexts_ExistInEveryLanguage(string language)
    {
        string previous = GameText.Current.Language;
        GameText.Current.SetLanguage(language).Should().BeTrue();
        try
        {
            foreach (PasswordChangeCode? code in new PasswordChangeCode?[] { null, PasswordChangeCode.Ok, PasswordChangeCode.WrongPassword })
            {
                string key = App.Gameplay.AccountPasswordInteraction.StatusKey(code, signOutOnly: false);
                GameText.Get(key).Should().NotBe(key);
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }
}
