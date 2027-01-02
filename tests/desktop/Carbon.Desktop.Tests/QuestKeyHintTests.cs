// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests;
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
            Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
            _ = localizer.SetLanguage(language);
            GameText.Current = localizer;

            QuestLetter.Words("quest.first_night.hint").Should()
                .Contain($" {GameText.KeyName(GameAction.Rest)} ").And.NotContain("{");
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
