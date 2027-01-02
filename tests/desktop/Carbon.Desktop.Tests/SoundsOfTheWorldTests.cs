// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio;
using Carbon.App.Audio.Creatures;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Tracking;
using Carbon.App.Hud.Banners;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Creature voices, thunder, the low-health warning and the steady biome bed.</summary>
public sealed class SoundsOfTheWorldTests
{
    private const float Frame = 0.05f;
    private const ushort Wolf = 103;
    private const ushort Slime = 101;

    private readonly NamedAudio _sound = NamedAudio.Create();
    private readonly WorldSoundDirector _director;

    public SoundsOfTheWorldTests() => _director = new WorldSoundDirector(_sound.Audio);

    [Fact]
    public void CreatureFamilies_EveryMonsterInTheConfigHasOne()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json")));
        List<string> without = [];
        foreach (JsonElement monster in document.RootElement.GetProperty("monsters").EnumerateArray())
        {
            if (CreatureFamilies.Of(monster.GetProperty("archetypeId").GetUInt16()) is null)
            {
                without.Add(monster.GetProperty("id").GetString()!);
            }
        }

        without.Should().BeEmpty("add the archetype to CreatureFamilies.Of");
    }

    [Theory]
    [InlineData(AttackPhase.Travel)]
    [InlineData(AttackPhase.Active)]
    [InlineData(AttackPhase.Recovery)]
    public void Creature_WindupThenRelease_IsHeardOnceEach(AttackPhase release)
    {
        this.Step(Monster(1, Wolf, 100f));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Windup));
        _sound.Started.Should().Equal("beast_windup");

        this.Wait(0.3f, Monster(1, Wolf, 100f, AttackPhase.Windup));
        _sound.Started.Should().HaveCount(1, "holding a phase is no new edge");

        this.Step(Monster(1, Wolf, 100f, release));
        _sound.Started.Should().Equal("beast_windup", "beast_strike");
        this.Wait(0.3f, Monster(1, Wolf, 100f, release));
        _sound.Started.Should().HaveCount(2);
    }

    [Fact]
    public void Creature_AttackWithoutWindup_StrikesOnce()
    {
        this.Step(Monster(1, Wolf, 100f));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Active));

        _sound.Started.Should().Equal("beast_strike");
    }

    [Fact]
    public void Creature_AlreadyAttackingWhenItComesIntoView_IsSilent()
    {
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Windup));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Windup));
        this.Wait(0.3f);
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Active));

        _sound.Started.Should().BeEmpty("it left view and came back mid-attack");
    }

    [Fact]
    public void Creature_SecondVoiceWithinAQuarterSecond_IsDropped()
    {
        this.Step(Monster(1, Wolf, 100f));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Windup));
        this.Wait(0.15f, Monster(1, Wolf, 100f, AttackPhase.Windup));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Active));
        _sound.Started.Should().Equal("beast_windup");

        this.Step(Monster(1, Wolf, 100f));
        this.Wait(0.3f, Monster(1, Wolf, 100f));
        this.Step(Monster(1, Wolf, 100f, AttackPhase.Windup));
        _sound.Started.Should().Equal("beast_windup", "beast_windup");
    }

    [Fact]
    public void Creatures_MoreThanSix_TheNearestKeepTheVoices()
    {
        static RemoteEntityView[] Pack(AttackPhase phase, params float[] distances)
        {
            RemoteEntityView[] pack = new RemoteEntityView[distances.Length];
            for (int i = 0; i < pack.Length; i++)
            {
                pack[i] = Monster((ulong)i + 1, Wolf, distances[i], phase);
            }

            return pack;
        }

        float[] six = [200f, 210f, 220f, 230f, 240f, 250f];
        this.Step(Pack(AttackPhase.None, [.. six, 600f, 100f]));

        // The first six windup together; the farther seventh finds no room, the nearer eighth takes one.
        RemoteEntityView[] attacking = Pack(AttackPhase.Windup, [.. six, 600f, 100f]);
        attacking[7] = attacking[7] with { Attack = default };
        this.Step(attacking);
        _sound.Started.Should().HaveCount(CreatureChoir.MaxVoices);
        _sound.VoicesStopped.Should().Be(0);

        attacking[7] = Monster(8, Wolf, 100f, AttackPhase.Windup);
        this.Step(attacking);
        _sound.Started.Should().HaveCount(CreatureChoir.MaxVoices + 1);
        _sound.VoicesStopped.Should().Be(1, "the farthest of the six made room");
    }

    [Fact]
    public void Creature_BeyondHearing_IsSilent()
    {
        this.Step(Monster(1, Wolf, 721f));
        this.Step(Monster(1, Wolf, 721f, AttackPhase.Windup));

        _sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void OtherPlayer_SwingIsHeardOnItsRisingEdge()
    {
        RemoteEntityView idle = Player(9);
        RemoteEntityView swinging = idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.AxeChop };
        this.Step(idle);
        this.Step(swinging);
        this.Step(swinging with { AttackAnimRemaining = 0.25f });

        _sound.Count("swing_heavy").Should().Be(1);
        _sound.Started.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(ActionAnimationKind.ConsumeItem)]
    [InlineData(ActionAnimationKind.None)]
    public void OtherPlayer_ActionWithoutAWeapon_IsSilentAndDoesNotHoldBackTheNextSwing(ActionAnimationKind kind)
    {
        RemoteEntityView idle = Player(9);
        this.Step(idle);
        this.Step(idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = kind });
        _sound.Started.Should().BeEmpty();

        this.Step(idle);
        this.Step(idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.Punch });
        _sound.Count("punch").Should().Be(1);
    }

    [Theory]
    [InlineData(ActionAnimationKind.SelfAura, "skill_nature")]
    [InlineData(ActionAnimationKind.FlameBurst, "skill_fire")]
    public void OtherPlayer_Skill_IsHeardOnceByItsElement(ActionAnimationKind kind, string file)
    {
        RemoteEntityView idle = Player(9);
        this.Step(idle);
        this.Step(idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = kind });
        this.Step(idle with { AttackAnimRemaining = 0.25f, ActiveActionKind = kind });

        _sound.Started.Should().Equal(file);
    }

    [Fact]
    public void OtherPlayer_Swing_DoesNotUseUpTheHerosCue()
    {
        RemoteEntityView idle = Player(9);
        this.Step(idle);
        this.Step(idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.SwordSlash });

        // The engine's clock has not moved: a shared id would still be cooling down.
        _sound.Audio.Play(WorldSoundCues.ActionCue(ActionAnimationKind.SwordSlash, ConsumedSound.Silent, onTile: false)!);

        _sound.Count("swing_sword").Should().Be(2);
    }

    [Fact]
    public void OtherPlayer_AlreadySwingingWhenSeen_IsSilent()
    {
        this.Step(Player(9) with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.SwordSlash });

        _sound.Started.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TheShaftWind_IsNotHeardByTheDead_NorOverALinkThatIsDown(bool dead, bool severed)
    {
        WorldSoundFrame frame = Meadow();
        frame.Shaft = new Vector2(64f, 0f);
        frame.Health = frame.Health with { Dead = dead };
        frame.Around = frame.Around with { Severed = severed };

        _director.Update(frame, [], Frame);
        _director.Update(frame, [], Frame);

        _sound.Started.Should().NotContain(file => file.Contains("shaft_wind"));
    }

    [Fact]
    public void Reconnect_WhileTheLinkIsDown_ForgetsInSilence_AndNoArrowStrikes()
    {
        RemoteEntityView arrow = new(3, EntityKind.Projectile, "arrow", new Vector2(64f, 0f), Vector2.Zero, 2f, 1f, 1f);
        this.Step();
        this.Step(arrow);
        _sound.Started.Clear();

        // The link drops, the roster is forgotten, and the world is filled again.
        WorldSoundFrame severed = Meadow();
        severed.Around = severed.Around with { Severed = true };
        _director.Update(severed, [arrow], Frame);
        _director.Update(severed, [], Frame);
        this.Step(arrow);
        this.Step(arrow);

        _sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void Impact_OnAnotherPlayer_HurtsLikeAPlayer()
    {
        this.Step(Player(9));
        _director.OnStrikeContact(Hit(9, killed: false));

        _sound.Count("player_hurt").Should().Be(1);
        _sound.Count("monster").Should().Be(0);

        _director.OnStrikeContact(Hit(9, killed: true, local: true));
        _sound.Count("monster").Should().Be(0, "a player does not die like a monster");
    }

    [Fact]
    public void Impact_OnACreature_UsesItsFamily_AlsoAfterItWasRemoved()
    {
        this.Step(Monster(1, Slime, 100f));
        _director.OnStrikeContact(Hit(1, killed: false));
        _sound.Started.Should().ContainSingle().Which.Should().StartWith("slime_hurt");

        // The killing blow arrives after the despawn, inside the cooldown of the hurt: the death is still heard.
        this.Step();
        _director.OnStrikeContact(Hit(1, killed: true));

        _sound.Started.Should().HaveCount(2).And.HaveElementAt(1, "slime_death");
        _sound.VoicesStopped.Should().Be(1, "the death takes over the hurt");
    }

    [Fact]
    public void Impact_KillsABoss_PitchedDownFamilyAndTheBossCue()
    {
        this.Step(Monster(1, 109, 100f) with { Rank = MonsterRank.Boss, CurrentHealth = 5f });
        _sound.Started.Clear();
        _sound.Pitches.Clear();
        _director.OnStrikeContact(Hit(1, killed: true));

        _sound.Started.Should().Equal("slime_death", "boss_death");
        _sound.Pitches[0].Should().BeLessThan(0.8f);
    }

    [Fact]
    public void Impact_OnAMonsterNobodySaw_UsesTheGeneralCues()
    {
        _director.OnStrikeContact(Hit(55, killed: true));

        _sound.Count("monster_hurt").Should().Be(1);
        _sound.Count("monster_death").Should().Be(1);
    }

    [Theory]
    [InlineData(10f, "thunder_crack", 0.5f)]
    [InlineData(12f, "thunder_crack", 0.6f)]
    [InlineData(13f, "thunder_roll", 0.65f)]
    [InlineData(100f, "thunder_roll", 3f)]
    public void Lightning_IsHeardLaterTheFartherItFell(float tiles, string clip, float seconds)
    {
        WorldSoundFrame frame = Meadow();
        _director.Update(frame, [], 0f);
        frame.Around = frame.Around with { LandedStrikes = 1, StrikePosition = new Vector2(tiles * frame.Around.TileSize, 0f) };
        // The hero hears from where they stand; the camera sits by the strike so that no distance cull hides a late clap.
        frame.Listener = frame.Around.StrikePosition;
        _director.Update(frame, [], 0f);

        _director.Update(frame, [], seconds - 0.02f);
        _sound.Started.Should().BeEmpty("the sound is still on its way");
        _director.Update(frame, [], 0.04f);
        _sound.Started.Should().ContainSingle().Which.Should().StartWith(clip);
    }

    [Fact]
    public void Heartbeat_StartsBelowAQuarterAndStopsAboveThirtyPercent()
    {
        this.Beats(25f).Should().Be(0, "a quarter is not below a quarter");
        this.Beats(24f).Should().Be(3);
        this.Beats(30f).Should().Be(3, "it stays on up to 30%");
        this.Beats(31f).Should().Be(0);
        this.Beats(29f).Should().Be(0, "and needs to fall below a quarter again");
    }

    [Fact]
    public void Heartbeat_IsTwiceAsFastBelowTenPercent() => this.Beats(9f).Should().Be(6);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Heartbeat_StopsOnDeathAndInMenus(bool dead, bool windowOpen)
    {
        this.Beats(5f).Should().BePositive();
        _sound.Started.Clear();
        WorldSoundFrame frame = Hurt(5f);
        frame.Health = frame.Health with { Dead = dead };
        frame.Results = frame.Results with { Open = windowOpen };
        for (int i = 0; i < 40; i++)
        {
            _director.Update(frame, [], Frame);
        }

        _sound.Count("heartbeat").Should().Be(0);
    }

    [Fact]
    public void Heartbeat_HoldsMusicFourDecibelsDown()
    {
        float Settled(float health)
        {
            WorldSoundFrame frame = Hurt(health);
            for (int i = 0; i < 120; i++)
            {
                _director.Update(frame, [], Frame);
                _sound.Audio.Update(Frame);
            }

            return _sound.MusicGain;
        }

        float healthy = Settled(100f);
        (Settled(10f) / healthy).Should().BeApproximately(MathF.Pow(10f, -4f / 20f), 0.01f);
        Settled(100f).Should().BeApproximately(healthy, 0.001f);
    }

    [Fact]
    public void Vignette_LowHealth_BeatsBetweenNinetyAndOneHundredSeventy_EveryBeat()
    {
        LowHealthWatch watch = new();
        float Alpha(float health, float time, bool inMenu = false)
        {
            watch.Step(Wounded(health), time, inMenu, new DisplaySettings());
            return watch.Alpha;
        }

        Alpha(20f, 0f).Should().Be(90f);
        Alpha(20f, LowHealthBeat.PeriodSeconds * 0.5f).Should().Be(170f);
        Alpha(5f, LowHealthBeat.PeriodSeconds).Should().BeApproximately(90f, 0.01f);
        Alpha(20f, 0f, inMenu: true).Should().Be(0f);
        Alpha(28f, 0f).Should().Be(0f, "after a menu it starts again below a quarter only");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Vignette_ReducedFlashesOrMotion_IsSteady(bool flashes, bool motion)
    {
        LowHealthWatch watch = new();
        DisplaySettings display = new() { ReduceFlashes = flashes, ReduceMotion = motion };

        foreach (float time in (float[])[0f, 0.55f])
        {
            watch.Step(Wounded(5f), time, inMenu: false, display);
            watch.Alpha.Should().Be(130f);
        }
    }

    [Theory]
    [InlineData(0.45f, 0, 150f)]
    [InlineData(0f, 1, -1f)]
    [InlineData(0f, 2, -1f)]
    [InlineData(0f, 14, -1f)]
    public void Vignette_OtherEdges_OutrankLowHealth(float hit, int effect, float alpha)
    {
        LocalStatusEffect[] effects = effect == 0 ? [] : [new LocalStatusEffect((ushort)effect, 1, 5f, 10f, 0.5f, 1, 0)];
        IWorldReadModel world = Wounded(5f);
        world.Pose.VignetteTimer.Returns(hit);
        world.LocalStatusEffects.Returns(effects);
        LowHealthWatch watch = new();
        watch.Step(world, 0f, inMenu: false, new DisplaySettings());

        float drawn = DamageVignetteWidget.Resolve(world, 0f, watch.Alpha).Alpha;

        float withoutLowHealth = DamageVignetteWidget.Resolve(world, 0f).Alpha;
        withoutLowHealth.Should().BePositive();
        drawn.Should().Be(alpha < 0f ? withoutLowHealth : alpha);
    }

    [Fact]
    public void Bed_AShortStepIntoAnotherBiome_ChangesNothing()
    {
        this.Stand(BiomeKind.LushPlains, 0.1f);
        this.Stand(BiomeKind.DuneDesert, 1.9f);
        this.Stand(BiomeKind.LushPlains, 0.1f);
        this.Stand(BiomeKind.DuneDesert, 1.9f);
        _director.DesiredAmbience.Should().Be("amb_plains_day");
        _director.DesiredMusic.Should().Be("music_temperate_day");

        this.Stand(BiomeKind.DuneDesert, 0.2f);
        _director.DesiredAmbience.Should().Be("amb_desert");
        _director.DesiredMusic.Should().Be("music_arid_day");
    }

    [Fact]
    public void Bed_InlandWaterKeepsTheLand_TheSeaDoesNot()
    {
        this.Stand(BiomeKind.AncientForest, 0.1f);
        this.Stand(BiomeKind.ShallowWater, 5f);
        _director.DesiredAmbience.Should().Be("amb_forest_day", "a river is not the coast");

        this.Stand(BiomeKind.DeepOcean, 3f);
        this.Stand(BiomeKind.ShallowWater, 5f);
        _director.DesiredAmbience.Should().Be("amb_beach");
    }

    [Fact]
    public void Bed_TravelToAnotherWorld_ChangesAtOnce()
    {
        this.Stand(BiomeKind.LushPlains, 0.1f);
        WorldSoundFrame frame = Meadow();
        frame.Around = frame.Around with { WorldId = "rift" };
        frame.Stance = frame.Stance with { Biome = BiomeKind.FrozenTundra };
        _director.Update(frame, [], Frame);

        _director.DesiredAmbience.Should().Be("amb_snow");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hammer_IsHeardAtItsContact_OwnAndAnothers(bool own)
    {
        const float Seconds = 0.42f;
        WorldSoundFrame frame = Meadow();
        this.Step(Hammering(0f));
        for (float elapsed = 0f; elapsed < Seconds; elapsed += 0.02f)
        {
            if (own)
            {
                frame.Stance = frame.Stance with { Action = new ActionState(ActionAnimationKind.Hammer, Seconds, Seconds - elapsed, Vector2.UnitX, 0U, 0, OnTile: true) };
            }

            _director.Update(frame, own ? [] : [Hammering(Seconds - elapsed)], 0.02f);
            _sound.Audio.Update(0.02f);

            int expected = elapsed >= Seconds * ActPicture.ContactFraction(ActionAnimationKind.Hammer) ? 1 : 0;
            _sound.Count("build_place").Should().Be(expected, $"the hammer lands at its contact ({elapsed:F2} s)");
        }

        static RemoteEntityView Hammering(float remaining) =>
            Player(9) with { ActiveActionKind = ActionAnimationKind.Hammer, AttackAnimDuration = Seconds, AttackAnimRemaining = remaining };
    }

    [Fact]
    public void Director_FightStormAndLowHealth_AllocatesNothing()
    {
        RemoteEntityView[][] frames =
        [
            [Monster(1, Wolf, 100f), Player(9)],
            [Monster(1, Wolf, 100f, AttackPhase.Windup), Player(9) with { AttackAnimRemaining = 0.3f }],
        ];
        // NamedAudio records into lists, so this measures on an output that records nothing.
        using GameAudio quiet = SilentAudio();
        WorldSoundDirector measured = new(quiet);
        WorldSoundFrame frame = Hurt(5f);

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, i =>
        {
            frame.Around = frame.Around with { LandedStrikes = (uint)(i / 8) };
            measured.Update(frame, frames[i / 8 % 2], Frame);
            quiet.Update(Frame);
        });

        window.Bytes.Should().Be(0, $"the director runs every frame ({window})");
    }

    private static GameAudio SilentAudio()
    {
        Carbon.Graphics.Audio.Catalog.AudioCatalog catalog = Carbon.Graphics.Audio.Catalog.AudioCatalog.Parse(
            File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "audio", "audio.json")));
#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend; the caller disposes GameAudio.
        GameAudio audio = GameAudio.FromEngine(new Carbon.Graphics.Audio.AudioEngine(
            new CountingAudioBackend(), catalog, new Carbon.Graphics.Audio.Decoding.OggAssetSource(Path.Combine(RepositoryPaths.Root, "resources", "audio"))));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        return audio;
    }

    private static WorldSoundFrame Meadow() => new()
    {
        Stance = new HeroStance { Biome = BiomeKind.LushPlains, Action = ActionState.None },
        Health = new HeroHealth(100f, 100f, Dead: false),
        Around = new Surroundings { WorldKind = WorldKind.Overworld, WorldId = "overworld", TileSize = 32f },
    };

    private static WorldSoundFrame Hurt(float health)
    {
        WorldSoundFrame frame = Meadow();
        frame.Health = frame.Health with { Current = health };
        return frame;
    }

    // Heartbeats in 2.8 seconds at this health.
    private int Beats(float health)
    {
        _sound.Started.Clear();
        WorldSoundFrame frame = Hurt(health);
        for (int i = 0; i < 56; i++)
        {
            _director.Update(frame, [], Frame);
            _sound.Audio.Update(Frame);
        }

        return _sound.Count("heartbeat");
    }

    private static IWorldReadModel Wounded(float health)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.LocalPlayerHealth.Returns(health);
        world.LocalPlayerMaxHealth.Returns(100f);
        world.LocalStatusEffects.Returns([]);
        world.StatusEffectDefinitions.Returns(StatusEffectLoader.ShippedDefaults());
        world.Death.View.Returns((DeathView?)null);
        return world;
    }

    private static RemoteEntityView Monster(ulong id, ushort archetype, float x, AttackPhase phase = AttackPhase.None) =>
        new(id, EntityKind.Monster, "monster", new Vector2(x, 0f), Vector2.Zero, 8f, 50f, 50f, ArchetypeId: archetype,
            Attack: new AttackPhaseView(default, phase, 0f, default, default, 0f, 0f, default));

    private static RemoteEntityView Player(ulong id) =>
        new(id, EntityKind.Player, "other", new Vector2(64f, 0f), Vector2.Zero, 8f, 100f, 100f);

    private static StrikeImpactEvent Hit(ulong defender, bool killed, bool local = false) =>
        new(2, defender, new Vector2(100f, 0f), 5f, 50f, false, killed, IsLocalAttacker: local, IsLocalVictim: false);

    private void Step(params RemoteEntityView[] remotes) => _director.Update(Meadow(), remotes, Frame);

    private void Wait(float seconds, params RemoteEntityView[] remotes)
    {
        for (float passed = 0f; passed < seconds; passed += Frame)
        {
            this.Step(remotes);
        }
    }

    private void Stand(BiomeKind biome, float seconds)
    {
        WorldSoundFrame frame = Meadow();
        frame.Stance = frame.Stance with { Biome = biome };
        for (int i = 0; i < (int)MathF.Round(seconds / Frame); i++)
        {
            _director.Update(frame, [], Frame);
        }
    }
}
