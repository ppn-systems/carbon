// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every quest of the game has something to show on its stage.</summary>
public sealed class QuestPictureTests
{
    [Fact]
    public void EveryQuest_HasAPicture()
    {
        using Loaded loaded = new();
        MultiplayerSession world = loaded.World;
        world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "monsters", "progression", "quests"));
        QuestCatalog quests = world.Quests.Catalog;

        quests.Count.Should().BeGreaterThan(0);
        for (int i = 0; i < quests.Count; i++)
        {
            QuestPicture picture = QuestPicture.Of(quests[i]);
            QuestSubject.Find(world, world, picture).Id.Should().NotBe(0U, "{0} shows the {1} '{2}'", quests[i].Id, picture.Kind, picture.Code);
        }
    }

    private sealed class Loaded : IDisposable
    {
        public MultiplayerSession World { get; } = new(new ServerOptions(), new PathOptions());

        public void Dispose() => this.World.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
