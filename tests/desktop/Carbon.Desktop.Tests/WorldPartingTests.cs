// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Session;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Props;
using Carbon.App.VectorArt;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a parting from a world forgets (prompt 326): nothing of the old world is drawn in the new one, and nothing the
/// server said before it answered is thrown away.
/// </summary>
[Collection("GameText")]
public sealed class WorldPartingTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-parting-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;

    public WorldPartingTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        _features.Dispose();
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task Entry_NoticeAndSkillWaitToldBeforeTheAnswer_AreKept()
    {
        ScriptedWorldServer server = await ScriptedWorldServer.StartAsync().ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            _features.SignIn(server.Client, SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
            Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(Guid.NewGuid());
            SelectCharacter select = await server.ExpectAsync<SelectCharacter>().ConfigureAwait(true);
            _session.Feedback.Notify(HudNotice.Info("told before the answer"));
            using (PlayerStatsChangedEvent stats = new()
            {
                MaxHealth = 100f,
                CurrentHealth = 100f,
                MaxMana = 80f,
                MaxStamina = 100f,
                Cooldowns = new SkillCooldownWire[] { new() { SkillId = 7, RemainingSeconds = 9f } },
            })
            {
                _features.Take(stats);
            }

            await server.AnswerAsync<SelectCharacterReply>(select, static enter =>
            {
                enter.Status = OpStatus.Ok;
                enter.PlayerNetworkId = 9UL;
                enter.TickRate = 30;
                enter.TileSize = 32f;
                enter.WorldId = "skyhaven";
                enter.WorldKind = WorldKind.TownHub;
                enter.GeneratorKind = "skyhaven";
                enter.Frequency = 0.02f;
            }).ConfigureAwait(true);
            Task<ListInventory> asked = server.ExpectAsync<ListInventory>();
            _ = await Task.WhenAny(asked, entering).ConfigureAwait(true);
            if (entering.IsCompleted)
            {
                throw new InvalidOperationException((await entering.ConfigureAwait(true)).Message);
            }

            ListInventory bag = await asked.ConfigureAwait(true);
            await server.AnswerAsync<ListInventoryReply>(bag, static line =>
            {
                line.IsEndOfStream = true;
                line.IsTerminator = true;
            }).ConfigureAwait(true);
            (await Eventually.CompletesAsync(entering, "the world entry is answered").ConfigureAwait(true)).Succeeded.Should().BeTrue();

            _session.Feedback.Notices.Select(static n => n.Text).Should().Contain("told before the answer");
            _session.Waits.Cooldown(7).Should().Be(9f);
        }
    }

    [Fact]
    public async Task SignOut_DropsTheSheetsStillToBeDrawn()
    {
        _session.Feedback.Vfx.Add(default);
        _session.Feedback.Combat.Add(default);

        await _session.LogoutAsync().ConfigureAwait(true);

        _session.Feedback.Vfx.Should().BeEmpty();
        _session.Feedback.Combat.Should().BeEmpty();
    }

    [Fact]
    public void Journey_DropsWhatWaitsToBeDrawnOfTheWorldLeft_AndKeepsTheNotices()
    {
        _session.Feedback.Combat.Add(default);
        _session.Feedback.StrikeImpacts.Add(default);
        _session.Feedback.PropImpacts.Add(default);
        _session.Feedback.ItemBreaks.Add(default);
        _session.Feedback.Vfx.Add(new WorldVfxEvent(default, Vector2.Zero, DelaySeconds: 0.11f));
        _session.Feedback.Notify(HudNotice.Info("still to be read"));

        this.Journey();

        _session.Feedback.Combat.Should().BeEmpty();
        _session.Feedback.StrikeImpacts.Should().BeEmpty();
        _session.Feedback.PropImpacts.Should().BeEmpty();
        _session.Feedback.ItemBreaks.Should().BeEmpty();
        _session.Feedback.Vfx.Should().BeEmpty();
        _session.Feedback.Notices.Should().ContainSingle();
    }

    [Fact]
    public void Journey_ABlowOfTheNewWorldBeforeTheFrame_IsStillShown()
    {
        _session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        this.Journey();
        using (EntityEnteredViewEvent struck = new() { NetworkId = 5UL, Kind = EntityKind.Monster, Radius = 7f, CurrentHealth = 30f, MaxHealth = 30f })
        {
            _features.Take(struck);
        }

        using (CombatHitEvent blow = new() { AttackerNetworkId = JoinRunPushes.Own, DefenderNetworkId = 5UL, Damage = 8f })
        {
            _features.Take(blow);
        }

        int waiting = _session.Feedback.StrikeImpacts.Count;
        _session.ReplicatedWorld.Drain(_session.Parts.Scene.Inbox);

        waiting.Should().BeGreaterThan(0);
        _session.Feedback.StrikeImpacts.Should().HaveCount(waiting);
    }

    [Fact]
    public void Renderer_AnotherWorld_DropsNumbersSheetsAndBentGrass_KeepingTheHeroesBars()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using WorldSceneRenderer renderer = new(device, new ViewOptions(), TestMachine.Resources, VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        renderer.EnsureWorldBound(new StillWorld());
        CombatFeedbackTracker tracker = Field<CombatFeedbackTracker>(renderer);
        tracker.Texts.Add(new CombatFeedbackEvent(Vector2.Zero, 4f, IsCritical: false, IsHeal: false), default);
        tracker.SpawnStrikeBurst(Vector2.Zero, Vector2.UnitX, default, 1f);
        SpriteVfxLayer sheets = Field<SpriteVfxLayer>(Part(renderer, "SpriteVfxPass"));
        SetField(sheets, "_count", 1);
        GrassBend grass = Field<GrassBend>(Part(renderer, "StandingPass"));
        FoliageTrampleCache bent = Field<FoliageTrampleCache>(grass);
        bent.BeginFrame(0f);
        _ = bent.Smooth(FoliageTrampleCache.TileKey(1, 1), 1f);
        object bars = tracker.Vitals;

        renderer.EnsureWorldBound(new StillWorld());

        Enumerable.Range(0, CombatTextFeed.Capacity).Count(i => CombatTextFeed.IsAlive(tracker.Texts.FromOldest(i))).Should().Be(0);
        tracker.LiveParticleCount.Should().Be(0);
        ((int)sheets.GetType().GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sheets)!).Should().Be(0);
        bent.Count.Should().Be(0);
        tracker.Vitals.Should().BeSameAs(bars);
    }

    private void Journey()
    {
        using WorldZoneTransferredEvent transfer = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "cave_1",
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "cavern",
            WorldSeed = 1337UL,
            Frequency = 0.02f,
        };
        _features.Take(transfer);
    }

    // The one field of a type, found by its type so that a rename does not break the test.
    private static T Field<T>(object of) => (T)of.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(static f => f.FieldType == typeof(T)).GetValue(of)!;

    // The one field of a type the test cannot name.
    private static object Part(object of, string typeName) => of.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(f => f.FieldType.Name == typeName).GetValue(of)!;

    private static void SetField(object of, string name, object value) =>
        of.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(of, value);
}
