// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The titles of the menu screens are written in one manner: none in capitals only.</summary>
public sealed class MenuTitleTests
{
    private static readonly string[] s_titles =
    [
        "singleplayer.header",
        "login.header.server",
        "profile.header",
        "server_join.register_header",
        "server_join.login_header",
        "server_join.change_name_header",
    ];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void MenuTitle_IsNotWrittenAllInCapitals(string language)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = localizer.SetLanguage(language);

        foreach (string key in s_titles)
        {
            string title = localizer.Text(key);

            title.Should().NotBe(key, "the title has a text");
            title.Should().NotBe(title.ToUpperInvariant(), "{0} is not written all in capitals", key);
        }
    }
}
