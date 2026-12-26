// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Biomes;
using Carbon.Desktop.Abstractions.Audio;

namespace Carbon.Desktop.Audio;

/// <summary>
/// Turns world state and feedback events into cues (ADR-057): combat, movement, harvest, loot, systems, modal
/// open/close, ambience by biome/day/rain and music by zone/biome/day with combat and boss takeovers. Client only:
/// it observes, never sends. Allocation-free per frame.
/// </summary>
public sealed class WorldSoundDirector : IWorldSoundSink
{
    /// <summary>Seconds combat music lingers after the last local strike or hit.</summary>
    public const float CombatLingerSeconds = 8f;

    private readonly GameAudio _audio;
    private WorldSoundFrame _previous;
    private bool _primed;
    private float _combatTimer;
    private readonly ActorVoices _voices;
    private readonly BossVoice _boss;
    private readonly ArrowVoice _arrows;
    private readonly StatusVoice _statuses;
    private readonly HeroMovementVoice _movement;
    private readonly ActVoice _act;
    private readonly SpoilsVoice _spoils;
    private readonly ResultsVoice _results;
    private readonly DoorVoice _doors;
    private readonly JourneyVoice _journey;
    private readonly HeartbeatVoice _heart;
    private readonly HearthVoice _hearth;
    private readonly WreckVoice _wreck;
    private readonly SheetVoice _sheets;
    private readonly ThunderQueue _thunder = new();
    private readonly CastVoice _cast = new();
    private BiomeBed _bed;

    /// <summary>Initializes a new instance of the <see cref="WorldSoundDirector"/> class.</summary>
    /// <param name="audio">Audio service.</param>
    public WorldSoundDirector(GameAudio audio)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _movement = new HeroMovementVoice(audio);
        _act = new ActVoice(audio);
        _spoils = new SpoilsVoice(audio);
        _results = new ResultsVoice(audio);
        _doors = new DoorVoice(audio);
        _journey = new JourneyVoice(audio);
        _heart = new HeartbeatVoice(audio);
        _hearth = new HearthVoice(audio);
        _wreck = new WreckVoice(audio);
        _sheets = new SheetVoice(audio);
        _voices = new ActorVoices(audio);
        _boss = new BossVoice(audio);
        _arrows = new ArrowVoice(audio);
        _statuses = new StatusVoice(audio);
    }

    /// <summary>Gets the music cue the director last asked for (tests, diagnostics).</summary>
    public string? DesiredMusic { get; private set; }

    /// <summary>Gets the ambience cue the director last asked for.</summary>
    public string? DesiredAmbience { get; private set; }

    /// <summary>Gets a value indicating whether a boss fight is driving the music.</summary>
    internal bool BossEngaged => _boss.Engaged;

    /// <summary>Advances one frame.</summary>
    /// <param name="frame">This frame's world state.</param>
    /// <param name="remotes">Visible remote entities (projectiles and bosses are read from it).</param>
    /// <param name="dt">Frame seconds.</param>
    public void Update(in WorldSoundFrame frame, IReadOnlyList<RemoteEntityView> remotes, float dt)
    {
        ArgumentNullException.ThrowIfNull(remotes);
        _audio.Engine.ListenerPosition = frame.Listener;
        _combatTimer = MathF.Max(0f, _combatTimer - dt);
        _boss.Advance(dt);
        // While the link is down the world stands still: whoever was in sight is forgotten, and nobody is heard.
        if (frame.Around.Severed)
        {
            this.ForgetSighted();
        }

        if (!_primed)
        {
            _previous = frame;
            _primed = true;
        }

        _movement.Update(frame.Stance, _previous.Stance, frame.Health.Dead, dt);
        this.UpdateEdges(in frame);
        _cast.Update(_audio, frame.Line, _previous.Line.View.Phase, frame.Stance.Position, dt);
        this.UpdateThunder(in frame, dt);
        _heart.Update(frame.Health, frame.Results.Open, dt);
        _voices.Advance(dt);
        _hearth.Update(frame.Around, frame.Stance.Position);
        if (!frame.Around.Severed)
        {
            this.UpdateRemotes(in frame, remotes);
        }

        this.UpdateBeds(in frame, dt);
        _previous = frame;
    }

    /// <summary>Voices a forge animation beat (replaces the old <c>[ForgeSfx]</c> console line).</summary>
    /// <param name="cue">Forge beat.</param>
    public void OnForgeCue(ForgeSfxCue cue) => _results.Forge(cue);

    /// <summary>Voices a player-to-player trade moment.</summary>
    /// <param name="cue">Trade moment.</param>
    public void OnPlayerTradeCue(PlayerTradeSfxCue cue) => _results.PlayerTrade(cue);

    /// <summary>Voices a HUD toast.</summary>
    public void OnNotification() => _results.Notify();

    /// <summary>Voices a refused action (no text needed: the sound says "no").</summary>
    public void OnRefused() => _results.Refuse();

    /// <inheritdoc />
    public void OnStrikeContact(in StrikeImpactEvent hit)
    {
        if (hit.IsLocalVictim)
        {
            _combatTimer = CombatLingerSeconds;
            _audio.Play(AudioCueIds.PlayerHurt);
            return;
        }

        if (hit.IsLocalAttacker)
        {
            _combatTimer = CombatLingerSeconds;
            _audio.PlayAt(hit.IsCritical ? AudioCueIds.Crit : AudioCueIds.Hit, hit.WorldPosition);
        }

        DefenderVoice defender = _voices.Hit(hit.DefenderNetworkId, hit.WorldPosition, hit.IsKilled);
        if (defender == DefenderVoice.Player)
        {
            _audio.PlayAt(AudioCueIds.OtherPlayerHurt, hit.WorldPosition);
        }
        else if (defender == DefenderVoice.Unknown && !hit.IsLocalAttacker)
        {
            _audio.PlayAt(AudioCueIds.MonsterHurt, hit.WorldPosition);
        }

        if (!hit.IsKilled)
        {
            return;
        }

        if (!_boss.Dies(hit.DefenderNetworkId, hit.WorldPosition) && defender == DefenderVoice.Unknown)
        {
            _audio.PlayAt(AudioCueIds.MonsterDeath, hit.WorldPosition);
        }
    }

    /// <inheritdoc />
    public void OnPropImpact(in PropImpactEvent impact, bool isLocalStrike) => _wreck.Impact(in impact, isLocalStrike);

    /// <inheritdoc />
    public void OnTreeLanded(Vector2 position) => _wreck.TreeLanded(position);

    /// <inheritdoc />
    public void OnItemBreak(in ItemBreakEvent itemBreak) => _wreck.ItemBroke(in itemBreak);

    /// <inheritdoc />
    public void OnWorldVfx(in WorldVfxEvent vfx) => _sheets.Appeared(in vfx);

    private void ForgetSighted()
    {
        _voices.Forget();
        _arrows.Forget();
        _statuses.Forget();
    }

    private void UpdateEdges(in WorldSoundFrame frame)
    {
        _act.Update(frame.Stance, _previous.Stance);

        if (frame.Health.Dead && !_previous.Health.Dead)
        {
            _audio.Play(AudioCueIds.PlayerDeath);
            _audio.Play(AudioCueIds.DeathSting);
            _audio.PlayMusic(null, 1f);
            this.DesiredMusic = null;
        }

        _spoils.Update(frame.Purse, _previous.Purse, frame.Results);

        _results.Update(frame.Results, _previous.Results);

        _doors.Update(frame.Around.DoorsMoved);

        if (_journey.Update(frame.Around, _previous.Around))
        {
            _boss.Forget();
            this.ForgetSighted();
            _thunder.Clear();
            _bed = default;
        }

        _statuses.HearHero(frame.Stance.Effects, _previous.Stance.Effects);
    }

    // ADR-091: a warned strike landed; its thunder arrives later the farther it fell.
    private void UpdateThunder(in WorldSoundFrame frame, float dt)
    {
        _thunder.Update(_audio, dt);
        if (frame.Around.LandedStrikes != _previous.Around.LandedStrikes)
        {
            _thunder.Add(frame.Around.StrikePosition, Vector2.Distance(frame.Around.StrikePosition, frame.Stance.Position) / frame.Around.TileSize);
            _thunder.Update(_audio, 0f);
        }
    }

    private void UpdateRemotes(in WorldSoundFrame frame, IReadOnlyList<RemoteEntityView> remotes)
    {
        _voices.Look();
        _arrows.Look();
        _statuses.Look();
        _boss.Look();
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Projectile)
            {
                _arrows.Observe(in entity);
                continue;
            }

            _voices.Observe(in entity);
            _statuses.Observe(in entity);
            _boss.Observe(in entity, frame.Stance.Position);
        }

        _arrows.Land();

        _boss.Settle();
    }

    private void UpdateBeds(in WorldSoundFrame frame, float dt)
    {
        BiomeKind biome = _bed.Follow(frame.Stance.Biome, dt);
        string ambience = WorldSoundCues.AmbienceCue(biome, frame.Around.Night);
        if (!string.Equals(ambience, this.DesiredAmbience, StringComparison.Ordinal))
        {
            this.DesiredAmbience = ambience;
            _audio.PlayAmbience(ambience);
        }

        if (frame.Health.Dead)
        {
            return;
        }

        string music = _audio.CombatMusic && _boss.Engaged ? AudioCueIds.MusicBoss
            : _audio.CombatMusic && _combatTimer > 0f ? AudioCueIds.MusicCombat
            : WorldSoundCues.ExplorationMusic(frame.Around.WorldKind, biome, frame.Around.Night);
        if (!string.Equals(music, this.DesiredMusic, StringComparison.Ordinal))
        {
            this.DesiredMusic = music;
            _audio.PlayMusic(music, music == AudioCueIds.MusicBoss ? 1.2f : 3f);
        }
    }
}
