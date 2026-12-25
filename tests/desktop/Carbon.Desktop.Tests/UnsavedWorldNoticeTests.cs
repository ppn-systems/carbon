// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Scenes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The notice of a local world that was not saved.</summary>
public sealed class UnsavedWorldNoticeTests
{
    [Theory]
    [InlineData(LocalWorldSave.NotSaved, "login.world_unsaved_failed")]
    [InlineData(LocalWorldSave.Killed, "login.world_unsaved_killed")]
    public void Notice_SaysWhy_AndWhereTheHostOutputIs(LocalWorldSave save, string reason)
    {
        UnsavedWorldDialog dialog = new(new LocalWorldStop(save, System.IO.Path.Combine("worlds", "one", "host-shutdown.log")));

        dialog.Lines.ToArray().Should().Equal(
            GameText.Get(reason),
            GameText.Get("login.world_unsaved_risk"),
            GameText.Get("login.world_unsaved_file"),
            System.IO.Path.Combine("worlds", "one"),
            "host-shutdown.log");
    }
}
