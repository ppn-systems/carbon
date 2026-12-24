// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Settings;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A quest that asks for a key names the one the game binds.</summary>
[Collection("GameText")]
public sealed class QuestKeyHintTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void FirstNightText_NamesTheRestKey(string language)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
            _ = localizer.SetLanguage(language);
            GameText.Current = localizer;

            QuestModalWidget.BodyText("first_night").Should()
                .Contain($" {GameText.Get(ControlBindings.Rest.KeyLabel)} ").And.NotContain("{");
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
