// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The pictures of a frame: rebuilt only when stale, and never over the list its reader still holds.</summary>
public sealed class FramePicturesTests
{
    private readonly ReplicatedWorld _world = new();
    private readonly FramePictures _pictures;

    public FramePicturesTests() => _pictures = new FramePictures(_world, new ServerClock(), new LocalAvatar(_world));

    [Fact]
    public void Views_AreRebuiltOnlyAfterAChange_AndLeaveTheListBeforeAlone()
    {
        this.Came(5UL);
        IReadOnlyList<RemoteEntityView> first = _pictures.Views;

        _pictures.Views.Should().BeSameAs(first);
        this.Came(6UL);
        IReadOnlyList<RemoteEntityView> second = _pictures.Views;

        second.Should().HaveCount(2).And.NotBeSameAs(first);
        first.Should().ContainSingle();
    }

    private void Came(ulong id)
    {
        using EntityEnteredViewEvent spawn = new() { NetworkId = id, Kind = EntityKind.Monster, CurrentHealth = 10f, MaxHealth = 10f };
        _world.Entities.Came(RemoteEntityState.FromSpawn(spawn, nameKey: null), serverTime: 0.0, player: Vector2.Zero);
    }
}
