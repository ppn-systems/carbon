// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// One scripted stream of what the server says of the others, with frames between, and everything the session shows after
/// each step, held against a recording (prompt 309). A change of the recording is a change of what the player sees.
/// </summary>
public sealed class RecordedRunTests
{
    private const ulong Hero = 9UL;
    private const ulong Ann = 700UL;
    private const ulong Bo = 701UL;
    private const ulong Slime = 800UL;
    private const ulong Veteran = 801UL;
    private const ulong Elite = 802UL;
    private const ulong Champion = 803UL;
    private const ulong Mythic = 804UL;
    private const ulong Boss = 805UL;
    private const ulong Wanderer = 806UL;
    private const ulong Smith = 900UL;
    private const ulong Pet = 901UL;
    private const ulong Loot = 902UL;

    private static readonly Vector2 s_annAt = new(100f, 40f);

    private RunFeatures _features = null!;
    private Action _frame = null!;
    private Action<ulong> _lock = null!;
    private Action _cycle = null!;
    private RunTranscript _transcript = null!;
    private ulong _tick = 100UL;

    [Fact]
    public async Task TheRecordedStream_ShowsWhatItShowed()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-recorded-run-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                _features = new RunFeatures(session);
                _transcript = new RunTranscript(session);
                _frame = () => session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                _lock = session.SetLockedTarget;
                _cycle = () => _ = session.CycleNearestHostileTarget();
                this.EnterTheWorld(session);
                this.Script();
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }

        string recording = Path.Combine(RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "Recording.txt");
        string seen = _transcript.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-recorded-run.actual.txt");
            await File.WriteAllTextAsync(actual, seen).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = seen.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            seen.Should().Be(recorded, $"line {line + 1} is the first that differs; what was seen is in {actual}");
        }
    }

    private static ushort Item(Func<ItemArchetype, bool> wanted) =>
        (ushort)ItemRules.LoadShippedDefaults().Items.All.ToArray().Where(wanted).Min(static item => item.Id);

    private void EnterTheWorld(MultiplayerSession session)
    {
        session.Feature<GameConfigSession>().Apply(Catalog());
        session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: Hero,
            worldId: "skyhaven",
            worldKind: WorldKind.TownHub,
            generatorKind: "skyhaven",
            worldSeed: 50501UL,
            frequency: 0.02f,
            position: Vector2.Zero));
        _transcript.Write("entered");
    }

    private static ConfigCatalog Catalog()
    {
        static ConfigCatalogEntry Entry(string name)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(File.ReadAllText(RepositoryPaths.ConfigFile(name + ".json")));
            return new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8);
        }

        return new ConfigCatalog(1U, [Entry("structures"), Entry("status_effects")]);
    }

    private void Script()
    {
        this.Arrivals();
        this.Movement();
        this.Acts();
        this.Casts();
        this.AttackPhases();
        this.Blows();
        this.Deaths();
        this.TheEnd();
    }

    private void Arrivals()
    {
        this.Spawn(Ann, EntityKind.Player, s_annAt, 120f, name: "ann");
        this.Spawn(Bo, EntityKind.Player, new Vector2(-60f, 30f), 90f, name: "bo");
        this.Spawn(Slime, EntityKind.Monster, new Vector2(60f, 0f), 50f, archetype: 101);
        this.Spawn(Veteran, EntityKind.Monster, new Vector2(70f, 20f), 80f, archetype: 101, rank: MonsterRank.Veteran);
        this.Spawn(Elite, EntityKind.Monster, new Vector2(90f, -30f), 200f, archetype: 102, rank: MonsterRank.Elite);
        this.Spawn(Champion, EntityKind.Monster, new Vector2(120f, 10f), 300f, archetype: 102, rank: MonsterRank.Champion);
        this.Spawn(Mythic, EntityKind.Monster, new Vector2(200f, 200f), 600f, archetype: 103, rank: MonsterRank.Mythic);
        this.Spawn(Boss, EntityKind.Monster, new Vector2(150f, 150f), 900f, archetype: 103, rank: MonsterRank.Boss, effects: ActorVisualEffectMask.Arriving);
        this.Spawn(Wanderer, EntityKind.Monster, new Vector2(-90f, -90f), 40f, archetype: 101);
        this.Spawn(Smith, EntityKind.Npc, new Vector2(20f, 20f), 1f, archetype: 1, name: "smith");
        this.Spawn(Pet, EntityKind.Pet, new Vector2(10f, 30f), 30f, name: "pet");
        using (EntityEnteredViewEvent loot = new()
        {
            NetworkId = Loot,
            Kind = EntityKind.LootDrop,
            Name = "loot",
            PositionX = 40f,
            PositionY = -20f,
            Radius = 5f,
            LootCount = 3,
            LootOwnerNetworkId = Ann,
            LootProtectionMs = 900,
        })
        {
            _features.Take(loot);
        }

        this.Seen("an owned drop");
        this.Frames(2);
        this.Spawn(Ann, EntityKind.Player, s_annAt, 120f, name: "ann");
        this.Frames(1);
    }

    private void Movement()
    {
        this.Delta("moved", (Ann, s_annAt, new Vector2(30f, 0f), 110f), (Slime, new Vector2(58f, 0f), new Vector2(-40f, 0f), 50f), (Hero, Vector2.Zero, Vector2.Zero, 77f));
        this.Frames(2);
        this.Delta("moved again", (Ann, s_annAt + new Vector2(2f, 0f), new Vector2(30f, 0f), 108f), (Boss, new Vector2(150f, 150f), Vector2.Zero, 900f));
        this.Frames(1);
        ulong late = _tick - 3UL;
        this.Delta("a late one", late, (Ann, s_annAt - new Vector2(4f, 0f), Vector2.Zero, 119f));
        this.Delta("of somebody unknown", (4242UL, Vector2.Zero, Vector2.Zero, 1f));
        this.Delta("standing", (Ann, s_annAt, Vector2.Zero, 108f), (Slime, new Vector2(56f, 0f), Vector2.Zero, 50f));
        this.Frames(3);
        using EntityEquipmentChangedEvent gear = new()
        {
            NetworkId = Ann,
            EquippedHeadId = 1,
            EquippedWeaponId = Item(static item => item.Category == ItemCategory.Weapon),
            WeaponUpgradeLevel = 4,
            Power = 900UL,
            MaxHealth = 150f,
        };
        _features.Take(gear);
        this.Seen("ann's gear");
        using EntityEquipmentChangedEvent own = new() { NetworkId = Hero, Power = 500UL, MaxHealth = 130f };
        _features.Take(own);
        this.Seen("own gear");
        _lock(Slime);
        this.Seen("target the slime");
        _cycle();
        this.Seen("the next one");
        _cycle();
        this.Seen("and the next");
    }

    private void Acts()
    {
        foreach (PlayerAct act in Enum.GetValues<PlayerAct>())
        {
            this.Act(Ann, act, 0, s_annAt + new Vector2(0f, 90f));
            this.Frames(2);
        }

        ushort sword = Item(static item => item.Category == ItemCategory.Weapon && item.ProjectileSpeed <= 0f);
        ushort bow = Item(static item => item.Category == ItemCategory.Weapon && item.ProjectileSpeed > 0f && (item.Capabilities & ToolCapabilities.MagicFocus) == 0);
        ushort staff = Item(static item => item.Category == ItemCategory.Weapon && (item.Capabilities & ToolCapabilities.MagicFocus) != 0);
        ushort pick = Item(static item => item.Category == ItemCategory.Tool && (item.Capabilities & ToolCapabilities.MineMineral) != 0);
        ushort axe = Item(static item => item.Category == ItemCategory.Tool && (item.Capabilities & ToolCapabilities.MineMineral) == 0);
        foreach (ushort held in new[] { sword, bow, staff, pick, axe })
        {
            this.Act(Bo, PlayerAct.Swing, held, new Vector2(0f, 30f));
            this.Frames(3);
        }

        // A combo that goes on, then one that lapses.
        for (int i = 0; i < 4; i++)
        {
            this.Act(Ann, PlayerAct.Swing, sword, s_annAt + new Vector2(90f, 0f));
            this.Frames(9);
        }

        this.Frames(40);
        this.Act(Ann, PlayerAct.Swing, sword, s_annAt + new Vector2(90f, 0f));
        this.Frames(1);
        this.Act(Ann, PlayerAct.Till, 0, new Vector2(float.NaN, float.PositiveInfinity));
        this.Frames(2);
        this.Delta("ann walks off her act", (Ann, s_annAt, new Vector2(60f, 0f), 108f));
        this.Frames(2);
        this.Delta("ann stops", (Ann, s_annAt, Vector2.Zero, 108f));
        this.Act(4242UL, PlayerAct.Eat, 0, Vector2.Zero);
    }

    private void Casts()
    {
        foreach (ushort skill in new ushort[]
        {
            1, TestSkillIds.ArcaneNovaId, 3, TestSkillIds.ShadowDashId, TestSkillIds.VenomVolleyId, TestSkillIds.ThunderstrikeId,
            TestSkillIds.IronAegisId,
        })
        {
            this.Cast(Ann, (byte)skill, s_annAt + new Vector2(70f, 30f), rank: 3);
            this.Frames(2);
        }

        this.Cast(Bo, AbilityInputEncoding.EncodePlayerProjectileCast(1), new Vector2(0f, 0f), rank: 1);
        this.Frames(1);
        this.Cast(Bo, AbilityInputEncoding.EncodePlayerProjectileCast(2), new Vector2(-60f, 30f), rank: 1);
        this.Frames(1);
        this.Cast(Bo, 0, new Vector2(10f, 10f), rank: 1);
        this.Cast(Hero, 1, new Vector2(10f, 10f), rank: 1);
        this.Cast(Bo, AbilityInputEncoding.EncodeFireworkCast(2), new Vector2(5f, -64f), rank: 1);
        this.Frames(3);
    }

    private void AttackPhases()
    {
        foreach (AttackPhase phase in new[] { AttackPhase.Windup, AttackPhase.Travel, AttackPhase.Active, AttackPhase.Recovery, AttackPhase.None })
        {
            this.Phase(Elite, phase, AttackKind.Spell, 0f);
            this.Phase(Slime, phase, AttackKind.Melee, 0f);
            this.Frames(3);
        }

        this.Phase(Champion, AttackPhase.Windup, AttackKind.Leap, 0.5f);
        this.Frames(2);
        this.Phase(Champion, AttackPhase.Active, AttackKind.Leap, 0.5f);
        this.Frames(8);
        this.Phase(4242UL, AttackPhase.Active, AttackKind.Spell, 0f);
    }

    private void Blows()
    {
        this.Blow(Bo, Slime, 7f, 43f);
        this.Blow(Hero, Veteran, 9f, 71f, critical: true);
        this.Frames(2);
        this.Blow(Hero, Veteran, 0f, 71f);
        this.Blow(Ann, Ann, -12f, 120f);
        this.Blow(Veteran, Ann, 4f, 104f, status: 1, level: 2);
        this.Blow(Veteran, Ann, 40f, 64f, status: 4, level: 1);
        this.Blow(Pet, Slime, 3f, 40f);
        this.Frames(2);
        this.Blow(Slime, Hero, 11f, 66f);
        this.Frames(5);
        this.Blow(Slime, Hero, 0f, 66f);
    }

    private void Deaths()
    {
        _lock(Veteran);
        this.Seen("target the veteran");
        this.Blow(Hero, Veteran, 80f, 0f, killed: true);
        this.Frames(1);
        this.Despawn(Veteran);
        this.Frames(1);

        _lock(Elite);
        this.Despawn(Elite);
        this.Frames(1);
        this.Blow(Hero, Elite, 3f, 1f);
        this.Blow(Hero, Elite, 90f, 0f, killed: true);
        this.Frames(1);

        this.Blow(Hero, Champion, 400f, 0f, killed: true);
        this.Frames(2);

        this.Delta("the mythic is nearly gone", (Mythic, new Vector2(200f, 200f), Vector2.Zero, 6f));
        this.Despawn(Mythic);
        this.Despawn(Wanderer);
        this.Frames(1);

        this.Blow(Boss, Bo, 90f, 0f, killed: true);
        this.Frames(2);
        this.Delta("bo stands up where they fell", (Bo, new Vector2(-60f, 30f), Vector2.Zero, 45f));
        this.Frames(2);

        _lock(Boss);
        this.Blow(Boss, Hero, 80f, 0f, killed: true);
        this.Frames(20);
        this.Frames(90);
    }

    private void TheEnd()
    {
        _lock(Boss);
        this.Seen("target the boss");
        _features.LoseTheConnection();
        this.Seen("the connection is lost");
        this.Frames(1);
    }

    private void Spawn(
        ulong id,
        EntityKind kind,
        Vector2 at,
        float health,
        ushort archetype = 0,
        MonsterRank rank = MonsterRank.Normal,
        ActorVisualEffectMask effects = ActorVisualEffectMask.None,
        string name = "")
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = id,
            Kind = kind,
            ArchetypeId = archetype,
            MonsterRank = rank,
            Name = name,
            PositionX = at.X,
            PositionY = at.Y,
            Radius = 7f,
            CurrentHealth = health,
            MaxHealth = health,
            Level = 3,
            VisualEffects = (ushort)effects,
        };
        _features.Take(spawn);
        this.Seen($"spawn {id}");
    }

    private void Despawn(ulong id)
    {
        using EntityLeftViewEvent despawn = new() { NetworkId = id };
        _features.Take(despawn);
        this.Seen($"despawn {id}");
    }

    private void Delta(string label, params (ulong Id, Vector2 At, Vector2 Velocity, float Health)[] rows)
    {
        _tick += 2UL;
        this.Delta(label, _tick, rows);
    }

    private void Delta(string label, ulong tick, params (ulong Id, Vector2 At, Vector2 Velocity, float Health)[] rows)
    {
        using EntityDeltaBatchEvent batch = new()
        {
            ServerTick = tick,
            NetworkIds = rows.Select(static row => row.Id).ToArray(),
            PositionsX = rows.Select(static row => row.At.X).ToArray(),
            PositionsY = rows.Select(static row => row.At.Y).ToArray(),
            VelocitiesX = rows.Select(static row => row.Velocity.X).ToArray(),
            VelocitiesY = rows.Select(static row => row.Velocity.Y).ToArray(),
            CurrentHealths = rows.Select(static row => row.Health).ToArray(),
            JumpHeights = rows.Select(static row => row.Velocity.Length() / 100f).ToArray(),
            VisualEffects = rows.Select(static _ => (ushort)0).ToArray(),
        };
        _features.Take(batch);
        this.Seen(label);
    }

    private void Act(ulong id, PlayerAct act, ushort itemId, Vector2 aim)
    {
        using PlayerActedEvent packet = new() { NetworkId = id, Act = act, ItemId = itemId, AimX = aim.X, AimY = aim.Y };
        _features.Take(packet);
        this.Seen($"act {id} {act} {itemId}");
    }

    private void Cast(ulong id, byte slot, Vector2 aim, byte rank)
    {
        using SkillCastEvent cast = new() { CasterNetworkId = id, AbilitySlot = slot, AimX = aim.X, AimY = aim.Y, SkillRank = rank };
        _features.Take(cast);
        this.Seen($"cast {id} {slot}");
    }

    private void Phase(ulong id, AttackPhase phase, AttackKind kind, float progress)
    {
        using EntityAttackPhaseEvent packet = new()
        {
            NetworkId = id,
            Phase = phase,
            AttackKind = kind,
            PhaseDurationTicks = 12,
            Progress = progress,
            DirectionX = 0.6f,
            DirectionY = 0.8f,
            TargetX = 30f,
            TargetY = 50f,
            AreaRadius = 96f,
            HalfAngleRadians = 0.7f,
            Shape = AttackAreaShape.Cone,
            VisualVfxId = VfxClipId.ChargeUpSmall,
        };
        _features.Take(packet);
        this.Seen($"phase {id} {phase} {kind}");
    }

    private void Blow(ulong attacker, ulong defender, float damage, float remaining, bool killed = false, bool critical = false, ushort status = 0, byte level = 0)
    {
        using CombatHitEvent hit = new()
        {
            AttackerNetworkId = attacker,
            DefenderNetworkId = defender,
            Damage = damage,
            RemainingHealth = remaining,
            IsKilled = killed,
            IsCritical = critical,
            StatusEffectId = status,
            StatusEffectLevel = level,
        };
        _features.Take(hit);
        this.Seen($"blow {attacker} on {defender} for {damage}{(killed ? " killing" : string.Empty)}");
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _frame();
        }

        this.Seen($"{count} frames");
    }

    private void Seen(string label) => _transcript.Write(label);
}
