// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player;
using Carbon.App.Networking.Player.Combat;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Player.Movement;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Maps.Generators;
using Carbon.Progression.Characters;
using Carbon.Testing;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// A hero on a scripted link, and what can be seen of them after each step, as text: the packets they sent in order with
/// their fields, the notices, the effects to draw, the pose, the waits, mana, stamina and where they stand.
/// </summary>
internal sealed class HeroActsRun : IAsyncDisposable
{
    public const ulong Seed = 50501UL;
    private const float Frame = 1f / 30f;

    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-acts-run-{Guid.NewGuid():N}");
    private readonly StringBuilder _text = new();
    private readonly JoinRunFeatures _features;
    private ScriptedWorldServer _server = null!;
    private ulong _serverTick = 100UL;

    public HeroActsRun()
    {
        this.Session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(this.Session);
    }

    public MultiplayerSession Session { get; }

    /// <summary>Gets the number of the last movement tick the server was sent.</summary>
    public uint LastSentTick { get; private set; }

    public float TileSize => this.Session.ChunkWorld.TileSize;

    public Vector2 Position => this.Session.LocalPlayerInterpolatedPosition;

    public override string ToString() => _text.ToString();

    public async ValueTask DisposeAsync()
    {
        await this.Session.DisposeAsync().ConfigureAwait(false);
        if (_server is not null)
        {
            await _server.DisposeAsync().ConfigureAwait(false);
        }

        _features.Dispose();
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    public async Task ConnectAsync()
    {
        _server = await ScriptedWorldServer.StartAsync().ConfigureAwait(false);
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food",
            "needs", "progression", "skills", "races", "water", "stamina"])
        {
            byte[] utf8 = await File.ReadAllBytesAsync(RepositoryPaths.ConfigFile(name + ".json")).ConfigureAwait(false);
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        _features.SignIn(_server.Client, new ConfigCatalog(1U, [.. entries]));
    }

    public void Enter(Vector2 position) =>
        this.Session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "overworld",
            worldKind: WorldKind.Overworld,
            generatorKind: "procedural",
            worldSeed: Seed,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: position));

    /// <summary>Puts the hero there, standing still, as a correction of the server does.</summary>
    public void MoveTo(Vector2 position)
    {
        this.Correct(position, this.LastSentTick);
        this.Step(1);
        this.Step(30);
    }

    public void Correct(Vector2 position, uint acknowledged)
    {
        using EntityDeltaBatchEvent batch = new()
        {
            ServerTick = ++_serverTick,
            LastProcessedClientTick = acknowledged,
            SelfPositionX = position.X,
            SelfPositionY = position.Y,
        };
        this.Session.Feature<RemoteEntitySession>().OnEntityDeltaBatchEvent(batch);
    }

    public void Step(int frames, Vector2 move = default, bool sprint = false, bool jump = false)
    {
        for (int i = 0; i < frames; i++)
        {
            this.Session.Update(Frame, move, sprint, jump && i == 0);
        }
    }

    public void Numbers(
        float mana = 80f,
        float stamina = 100f,
        CharacterTraits traits = CharacterTraits.None,
        CharacterProgressionState? progression = null)
    {
        using PlayerStatsChangedEvent stats = new()
        {
            MaxHealth = 100f,
            CurrentHealth = 100f,
            MaxMana = 80f,
            CurrentMana = mana,
            MaxStamina = 100f,
            CurrentStamina = stamina,
            Traits = traits,
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(progression ?? new CharacterProgressionState()),
        };
        _features.Take(stats);
    }

    /// <summary>Gives the hero the race, as their own spawn does.</summary>
    public void Race(ushort race)
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 9UL,
            Kind = EntityKind.Player,
            RaceId = race,
            BodyType = 1,
            PositionX = this.Position.X,
            PositionY = this.Position.Y,
            Radius = 7f,
            CurrentHealth = 100f,
            MaxHealth = 100f,
        };
        _features.Take(spawn);
    }

    public void Spawn(ulong id, Vector2 position)
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = id,
            Kind = EntityKind.Monster,
            ArchetypeId = 101,
            Name = "slime",
            PositionX = position.X,
            PositionY = position.Y,
            Radius = 7f,
            CurrentHealth = 50f,
            MaxHealth = 50f,
        };
        _features.Take(spawn);
    }

    public void Hold(string? code, int count = 1)
    {
        using InventorySlotChangedEvent held = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = 0,
                Stack = new ItemStackWire
                {
                    ItemId = code is null ? (ushort)0 : (ushort)this.Session.Items.Rules.ItemCatalog.ResolveId(code),
                    Quantity = code is null ? 0 : count,
                    Durability = code is null ? 0f : 100f,
                },
            },
        };
        this.Session.Feature<InventorySession>().OnSlotChanged(held);
    }

    public void Effects(params ushort[] ids)
    {
        using StatusEffectsChangedEvent sync = new()
        {
            Effects = ids.Select(static id => new StatusEffectWire { EffectId = id, Stacks = 1, RemainingMs = 600_000U, DurationMs = 600_000U, Magnitude = 1f, Level = 1 }).ToArray(),
        };
        this.Session.Feature<StatusEffectSession>().OnStatusEffectsChangedEvent(sync);
    }

    /// <summary>Says the hero is exhausted, as the server does.</summary>
    public void Exhausted()
    {
        using StaminaChangedEvent sync = new() { Exhausted = true };
        this.Session.Feature<StaminaSession>().OnStaminaChangedEvent(sync);
    }

    public void Note(string text) => _ = _text.Append(text).Append('\n');

    /// <summary>Writes down everything that can be seen now, and what was sent since the last time.</summary>
    public async Task SeeAsync(string step)
    {
        this.Note("== " + step);
        await this.SentAsync().ConfigureAwait(false);
        foreach (object notice in this.Session.Feedback.Notices)
        {
            this.Line("notice", notice);
        }

        foreach (object vfx in this.Session.Feedback.Vfx)
        {
            this.Line("vfx", vfx);
        }

        this.Session.Feedback.Notices.Clear();
        this.Session.Feedback.Vfx.Clear();
        this.Line("pose", this.Session.Pose.Action);
        this.Note($"facing {Vector(this.Session.Pose.Facing)} aim {Vector(this.Session.Pose.AimDirection)} " +
            $"swing {Number(this.Session.Pose.SwingTimer)}");
        SkillWaits waits = this.Session.Parts.Core.Local.Waits;
        this.Note($"lock {Number(waits.LockRemaining)}/{Number(waits.LockDuration)} cooldowns " +
            string.Join(' ', waits.Cooldowns.Where(static c => c.Value > 0f).OrderBy(static c => c.Key).Select(static c => $"{c.Key}={Number(c.Value)}")));
        this.Note($"mana {Number(this.Session.LocalPlayerMana)} stamina {Number(this.Session.LocalPlayerStamina)}" +
            $"{(this.Session.LocalPlayerStaminaExhausted ? " exhausted" : string.Empty)} flash {Number(this.Session.LocalPlayerStaminaFlash)}");
        this.Note($"at {Vector(this.Position)} height {Number(this.Session.LocalPlayerJumpHeight)}");
    }

    private static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static string Vector(Vector2 value) => $"({Number(value.X)} {Number(value.Y)})";

    private static string Value(object? value) => value switch
    {
        null => "-",
        float number => Number(number),
        double number => Number(number),
        Vector2 vector => Vector(vector),
        string or bool or Enum or byte or sbyte or short or ushort or int or uint or long or ulong =>
            Convert.ToString(value, CultureInfo.InvariantCulture)!,
        _ => Members(value, BindingFlags.Instance | BindingFlags.Public),
    };

    private static string Members(object value, BindingFlags which, string? without = null) =>
        "{" + string.Join(' ', value.GetType().GetProperties(which)
            .Where(p => p.GetIndexParameters().Length == 0 && p.Name != without)
            .Select(p => $"{p.Name}={Value(p.GetValue(value))}")) + "}";

    private void Line(string name, object value) => this.Note($"{name} {Value(value)}");

    // A sentinel after what the client sent says that all of it has arrived: one link keeps the order.
    private async Task SentAsync()
    {
        using (PacketScope<SelectTitle> lease = PacketFactory<SelectTitle>.Acquire())
        {
            lease.Value.TitleId = "sentinel";
            await _server.Client.SendAsync(lease.Value, false, CancellationToken.None).ConfigureAwait(false);
        }

        // A run of movement inputs that differ only by their tick is one line.
        string? movement = null;
        uint first = 0U;
        while (true)
        {
            IPacket packet = await _server.ExpectAsync<IPacket>().ConfigureAwait(false);
            string? fields = null;
            uint tick = 0U;
            if (packet is Contracts.Entities.Movement.C2S.MoveCharacter input)
            {
                tick = input.ClientTick;
                fields = Members(packet, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, "ClientTick");
            }

            if (movement is not null && (fields != movement || tick != this.LastSentTick + 1U))
            {
                this.Note($"sent MoveCharacter ticks {first}..{this.LastSentTick} {movement}");
                movement = null;
            }

            if (packet is SelectTitle { TitleId: "sentinel" })
            {
                break;
            }

            if (fields is null)
            {
                this.Note($"sent {packet.GetType().Name} {Members(packet, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)}");
                continue;
            }

            if (movement is null)
            {
                movement = fields;
                first = tick;
            }

            this.LastSentTick = tick;
        }

        _ = _server.TakeReceived();
    }
}
