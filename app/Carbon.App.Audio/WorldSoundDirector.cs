// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.Maps.Biomes;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Voices.Combat;
using Carbon.App.Audio.Voices.World;

namespace Carbon.App.Audio;

/// <summary>
/// Turns world state and feedback events into cues (ADR-057). It keeps the order in which the voices speak in a frame
/// and the frame before; each voice keeps its own state. Client only: it observes, never sends. Allocation-free.
/// </summary>
public sealed class WorldSoundDirector : IWorldSoundSink
{
    private readonly GameAudio _audio;
    private WorldSoundFrame _previous;
    private bool _primed;
    private readonly ActorVoices _voices;
    private readonly BossVoice _boss;
    private readonly SightedRound _sighted;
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
    private readonly MusicVoice _music;
    private readonly DreadVoice _dread;
    private readonly ShaftWindVoice _shaftWind;
    private readonly BlowVoice _blows;
    private readonly FireworkVoice _fireworks;
    private readonly ChargeVoice _charges;
    private readonly CraftVoice _craft;
    private readonly PasserVoice _passers;

    /// <summary>Initializes a new instance of the <see cref="WorldSoundDirector"/> class.</summary>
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
        _music = new MusicVoice(audio);
        _dread = new DreadVoice(audio);
        _shaftWind = new ShaftWindVoice(audio);
        _blows = new BlowVoice(audio, _voices, _boss, _music);
        _fireworks = new FireworkVoice(audio);
        _charges = new ChargeVoice(audio);
        _craft = new CraftVoice(audio);
        _passers = new PasserVoice(audio);
        _statuses = new StatusVoice(audio);
        _sighted = new SightedRound(_voices, new ArrowVoice(audio), _statuses, _boss, new SurfacingVoice(audio));
    }

    /// <summary>Gets the music cue the director last asked for (tests, diagnostics).</summary>
    public string? DesiredMusic => _music.Music;

    /// <summary>Gets the ambience cue the director last asked for.</summary>
    public string? DesiredAmbience => _music.Ambience;

    /// <summary>Gets a value indicating whether a boss fight is driving the music.</summary>
    internal bool BossEngaged => _boss.Engaged;

    /// <summary>Advances one frame.</summary>
    public void Update(in WorldSoundFrame frame, IReadOnlyList<RemoteEntityView> remotes, float dt)
    {
        ArgumentNullException.ThrowIfNull(remotes);
        _audio.Engine.ListenerPosition = frame.Listener;
        _music.Advance(dt);
        _boss.Advance(dt);
        _previous = _primed ? _previous : frame;
        _primed = true;

        _movement.Update(frame.Stance, _previous.Stance, frame.Around.TileSize, frame.Health.Dead, dt);
        this.UpdateEdges(in frame, dt);
        _cast.Update(_audio, frame.Line, _previous.Line.View.Phase, frame.Stance.Position, dt);
        _thunder.Follow(_audio, frame.Around, _previous.Around, frame.Stance.Position, dt);
        _heart.Update(frame.Health, frame.Results.Open, dt);
        _voices.Advance(dt);
        _hearth.Update(frame.Around, frame.Stance.Position);
        _fireworks.Update(frame.Fireworks);
        _charges.Update(frame.Charges);
        _craft.Update(frame.Made, _previous.Made, dt);
        // While the link is down the world stands still: whoever was in sight is forgotten, and nobody is heard.
        if (frame.Around.Severed)
        {
            _sighted.Forget();
            _passers.Forget();
        }
        else
        {
            _voices.Carry(frame.Passers);
            _passers.Update(frame.Passers, frame.Around.TileSize, dt);
            _sighted.Hear(remotes, frame.Stance.Position, frame.Stance.Biome == BiomeKind.SeaOfFire);
        }

        DreadView dread = frame.Dread;
        _dread.Update(in dread, frame.Listener, dt);
        // Nobody hears the shaft on the death screen or over a link that is down.
        _shaftWind.Update(frame.Health.Dead || frame.Around.Severed ? null : frame.Shaft, frame.Listener);
        _music.Update(frame.Stance.Biome, frame.Around, frame.Health.Dead, _boss.Engaged, dt, dread);
        _previous = frame;
    }

    /// <summary>Voices a forge animation beat (replaces the old <c>[ForgeSfx]</c> console line).</summary>
    public void OnForgeCue(ForgeSfxCue cue) => _results.Forge(cue);

    /// <summary>Voices a player-to-player trade moment.</summary>
    public void OnPlayerTradeCue(PlayerTradeSfxCue cue) => _results.PlayerTrade(cue);

    /// <summary>Voices a HUD toast.</summary>
    public void OnNotification() => _results.Notify();

    /// <summary>Voices a refused action (no text needed: the sound says "no").</summary>
    public void OnRefused() => _results.Refuse();

    /// <inheritdoc />
    public void OnStrikeContact(in StrikeImpactEvent hit) => _blows.Landed(in hit);

    /// <inheritdoc />
    public void OnPropImpact(in PropImpactEvent impact, bool isLocalStrike) => _wreck.Impact(in impact, isLocalStrike);

    /// <inheritdoc />
    public void OnMotherlodeStage(Vector2 position, bool wakesPack) => _wreck.StageBroke(position, wakesPack);

    /// <inheritdoc />
    public void OnTreeLanded(Vector2 position) => _wreck.TreeLanded(position);

    /// <inheritdoc />
    public void OnItemBreak(in ItemBreakEvent itemBreak) => _wreck.ItemBroke(in itemBreak);

    /// <inheritdoc />
    public void OnWorldVfx(in WorldVfxEvent vfx) => _sheets.Appeared(in vfx);

    private void UpdateEdges(in WorldSoundFrame frame, float dt)
    {
        _act.Update(frame.Stance, _previous.Stance, frame.Around.TileSize, dt);
        _music.Mourn(frame.Health.Dead, _previous.Health.Dead);
        _spoils.Update(frame.Purse, _previous.Purse, frame.Results);
        _results.Update(frame.Results, _previous.Results);
        _doors.Update(frame.Around.DoorsMoved);

        if (_journey.Update(frame.Around, _previous.Around))
        {
            _boss.Forget();
            _sighted.Forget();
            _passers.Forget();
            _thunder.Clear();
            _music.Forget();
            _movement.Arrive();
        }

        _movement.Ride(frame.Stance.Mount, dt);
        _statuses.HearHero(frame.Stance.Effects, _previous.Stance.Effects);
    }
}
