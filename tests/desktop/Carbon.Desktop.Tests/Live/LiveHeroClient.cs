// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Containers;
using FluentAssertions;

namespace Carbon.Desktop.Tests.Live;

/// <summary>One of the heroes of a <see cref="LiveWorld"/>: its client, and everything the client has been told.</summary>
internal sealed class LiveHeroClient(string name, MultiplayerSession client) : IAsyncDisposable
{
    public string Name { get; } = name;

    public MultiplayerSession Client { get; } = client;

    /// <summary>Gets or sets the walk key the hero holds in every frame of the world.</summary>
    public Vector2 Walk { get; set; }

    /// <summary>Gets every HUD notice so far.</summary>
    public List<HudNotice> Notices { get; } = [];

    /// <summary>Gets every chat line so far.</summary>
    public List<ChatLine> Lines { get; } = [];

    /// <summary>Registers an account and creates its one character.</summary>
    public static async Task<Guid> CreateCharacterAsync(MultiplayerSession client, ushort port, string account, string name)
    {
        AuthenticationOutcome registered = await client.RegisterAsync("127.0.0.1", port, account, "password123").ConfigureAwait(true);
        registered.Succeeded.Should().BeTrue("the server answered {0}", registered);
        CharacterCreationOutcome created = await client.CreateCharacterAsync(name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
        created.Succeeded.Should().BeTrue(created.Status.ToString());
        return (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
    }

    public ValueTask DisposeAsync() => this.Client.DisposeAsync();

    public void Drain()
    {
        this.Client.Events.DrainHudNotifications(this.Notices);
        this.Client.Chat.DrainIncoming(this.Lines);
    }

    /// <summary>Gets the other hero as this client sees it, or <see langword="null"/> while it is out of sight.</summary>
    public RemoteEntityView? See(LiveHeroClient other)
    {
        foreach (RemoteEntityView view in this.Client.RemoteEntities.Where(v => v.Kind == EntityKind.Player))
        {
            if (view.Name == other.Name)
            {
                return view;
            }
        }

        return null;
    }

    /// <summary>Counts the items of one kind in the bag this client shows.</summary>
    public int Count(uint itemId)
    {
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        this.Client.CopyInventorySlots(slots);
        return slots.Where(s => s.ItemId == itemId).Sum(s => s.Quantity);
    }

    public ushort SlotOf(uint itemId)
    {
        for (int i = 0; i < PlayerInventoryLayout.TotalCapacity; i++)
        {
            if (this.Client.GetInventorySlot(i).ItemId == itemId)
            {
                return (ushort)i;
            }
        }

        throw new InvalidOperationException($"{this.Name} holds no item {itemId}");
    }

    public Vector2 Position => this.Client.LocalPlayerInterpolatedPosition;
}
