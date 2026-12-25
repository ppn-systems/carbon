// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Hud;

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

    /// <summary>Distance (world pixels) at which a wounded boss counts as engaged.</summary>
    public const float BossEngageDistance = 640f;

    /// <summary>How far music and ambience go down while the heart beats.</summary>
    public const float HeartbeatDuckDecibels = -4f;

    private const int MaxTrackedProjectiles = 64;
    private const int MaxTrackedStatusActors = 64;

    private readonly GameAudio _audio;
    private readonly ulong[] _projectileIds = new ulong[MaxTrackedProjectiles];
    private readonly Vector2[] _projectilePositions = new Vector2[MaxTrackedProjectiles];
    private readonly ulong[] _seenIds = new ulong[MaxTrackedProjectiles];
    private readonly Vector2[] _seenPositions = new Vector2[MaxTrackedProjectiles];
    private readonly ulong[] _statusActorIds = new ulong[MaxTrackedStatusActors];
    private readonly ActorVisualEffectMask[] _statusActorMasks = new ActorVisualEffectMask[MaxTrackedStatusActors];
    private readonly ulong[] _seenStatusIds = new ulong[MaxTrackedStatusActors];
    private readonly ActorVisualEffectMask[] _seenStatusMasks = new ActorVisualEffectMask[MaxTrackedStatusActors];
    private int _projectileCount;
    private int _statusActorCount;
    private WorldSoundFrame _previous;
    private bool _primed;
    private bool _remotesPrimed;
    private float _stepTimer;

    // Seconds until the float is seen to land and the fish to break out; negative when nothing is waited for.
    private float _landsIn = -1f;
    private float _breaksIn = -1f;
    private float _swimTimer;
    private float _combatTimer;
    private ulong _bossId;

    // The blow that kills a boss is presented after the boss has left view, so it is remembered for a moment.
    private const float BossMemorySeconds = 3f;
    private ulong _rememberedBossId;
    private float _rememberedBossSeconds;
    private readonly SoundLoop _furnaceLoop = new(AudioCueIds.Furnace);
    private readonly SoundLoop _campfireLoop = new(AudioCueIds.Campfire);
    private readonly SoundLoop _rainLoop = new(AudioCueIds.Rain);
    private readonly ActorVoices _voices;
    private readonly BossEntranceVoice _bossVoice;
    private readonly ThunderQueue _thunder = new();
    private BiomeBed _bed;
    private bool _lowHealth;
    private float _beatTimer;

    /// <summary>Initializes a new instance of the <see cref="WorldSoundDirector"/> class.</summary>
    /// <param name="audio">Audio service.</param>
    public WorldSoundDirector(GameAudio audio)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _voices = new ActorVoices(audio);
        _bossVoice = new BossEntranceVoice(audio);
    }

    /// <summary>Gets the music cue the director last asked for (tests, diagnostics).</summary>
    public string? DesiredMusic { get; private set; }

    /// <summary>Gets the ambience cue the director last asked for.</summary>
    public string? DesiredAmbience { get; private set; }

    /// <summary>Gets a value indicating whether a boss fight is driving the music.</summary>
    internal bool BossEngaged => _bossId != 0;

    /// <summary>Advances one frame.</summary>
    /// <param name="frame">This frame's world state.</param>
    /// <param name="remotes">Visible remote entities (projectiles and bosses are read from it).</param>
    /// <param name="dt">Frame seconds.</param>
    public void Update(in WorldSoundFrame frame, IReadOnlyList<RemoteEntityView> remotes, float dt)
    {
        ArgumentNullException.ThrowIfNull(remotes);
        _audio.Engine.ListenerPosition = frame.Listener;
        _combatTimer = MathF.Max(0f, _combatTimer - dt);
        _rememberedBossSeconds = MathF.Max(0f, _rememberedBossSeconds - dt);
        if (!_primed)
        {
            _previous = frame;
            _primed = true;
        }

        this.UpdateMovement(in frame, dt);
        this.UpdateEdges(in frame);
        this.UpdateFishing(in frame, dt);
        this.UpdateThunder(in frame, dt);
        this.UpdateHeartbeat(in frame, dt);
        _voices.Advance(dt);
        this.UpdateLoops(in frame);
        this.UpdateRemotes(in frame, remotes);
        this.UpdateBeds(in frame, dt);
        _previous = frame;
    }

    /// <summary>Voices a forge animation beat (replaces the old <c>[ForgeSfx]</c> console line).</summary>
    /// <param name="cue">Forge beat.</param>
    public void OnForgeCue(ForgeSfxCue cue) => _audio.Play(cue switch
    {
        ForgeSfxCue.ChargeStart => AudioCueIds.ForgeCharge,
        ForgeSfxCue.HammerStrike => AudioCueIds.ForgeHammer,
        ForgeSfxCue.SuccessChime => AudioCueIds.ForgeSuccess,
        ForgeSfxCue.DullClank => AudioCueIds.ForgeNoChange,
        ForgeSfxCue.Crack => AudioCueIds.ForgeCrack,
        ForgeSfxCue.Shatter or _ => AudioCueIds.ForgeShatter,
    });

    /// <summary>Voices a player-to-player trade moment (ADR-059): request, button, swap, or an end without one.</summary>
    /// <param name="cue">Trade moment.</param>
    public void OnPlayerTradeCue(PlayerTradeSfxCue cue) => _audio.Play(cue switch
    {
        PlayerTradeSfxCue.Invite => AudioCueIds.UiNotify,
        PlayerTradeSfxCue.Button => AudioCueIds.UiClick,
        PlayerTradeSfxCue.Completed => AudioCueIds.TradeSell,
        PlayerTradeSfxCue.Ended or _ => AudioCueIds.UiError,
    });

    /// <summary>Voices a HUD toast.</summary>
    public void OnNotification() => _audio.Play(AudioCueIds.UiNotify);

    /// <summary>Voices a refused action (no text needed: the sound says "no").</summary>
    public void OnRefused() => _audio.Play(AudioCueIds.UiError);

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

        if (hit.DefenderNetworkId != 0 && hit.DefenderNetworkId == _rememberedBossId && _rememberedBossSeconds > 0f)
        {
            _audio.PlayAt(AudioCueIds.BossDeath, hit.WorldPosition);
            _rememberedBossId = 0;
            _bossId = 0;
        }
        else if (defender == DefenderVoice.Unknown)
        {
            _audio.PlayAt(AudioCueIds.MonsterDeath, hit.WorldPosition);
        }
    }

    /// <inheritdoc />
    public void OnPropImpact(in PropImpactEvent impact, bool isLocalStrike)
    {
        if (impact.WasTierBlocked)
        {
            if (isLocalStrike)
            {
                this.OnRefused();
            }

            return;
        }

        if (impact.Category == PropCategory.Structure && impact.IsDestroyed)
        {
            _audio.PlayAt(AudioCueIds.BuildBreak, impact.WorldPosition);
            return;
        }

        if (impact.Category == PropCategory.Structure && !isLocalStrike)
        {
            _audio.PlayAt(AudioCueIds.StructureSiegeHit, impact.WorldPosition);
            return;
        }

        _audio.PlayAt(WorldSoundCues.HarvestCue(impact.Category, impact.PropType, impact.Material), impact.WorldPosition);

        // A felled tree is heard to break when it meets the ground.
        if (impact.IsDestroyed && !(MapProp.IsTree(impact.PropType) && impact.Previous.IsFullStage))
        {
            _audio.PlayAt(AudioCueIds.HarvestBreak, impact.WorldPosition);
        }
    }

    /// <inheritdoc />
    public void OnTreeLanded(Vector2 position) => _audio.PlayAt(AudioCueIds.HarvestBreak, position);

    /// <inheritdoc />
    public void OnItemBreak(in ItemBreakEvent itemBreak) => _audio.PlayAt(AudioCueIds.ForgeCrack, itemBreak.WorldPosition);

    /// <inheritdoc />
    public void OnWorldVfx(in WorldVfxEvent vfx)
    {
        string? cue = WorldSoundCues.VfxCue(vfx.ClipId);
        if (cue is not null)
        {
            _audio.PlayAt(cue, vfx.Position);
        }
    }

    private static bool IsNewAction(in ActionState now, in ActionState before) =>
        now.IsActive && (!before.IsActive || now.Kind != before.Kind || now.ComboStep != before.ComboStep || now.RemainingSeconds > before.RemainingSeconds + 0.01f);

    private void UpdateMovement(in WorldSoundFrame frame, float dt)
    {
        bool grounded = frame.JumpHeight <= 0.01f;
        bool wasGrounded = _previous.JumpHeight <= 0.01f;
        if (wasGrounded && !grounded)
        {
            _audio.Play(AudioCueIds.Jump);
        }
        else if (!wasGrounded && grounded)
        {
            _audio.Play(frame.Swim == SwimState.Walking ? AudioCueIds.Land : AudioCueIds.Splash);
        }

        bool inDeepWater = frame.Swim is SwimState.Swimming or SwimState.Diving;
        if (inDeepWater && _previous.Swim is SwimState.Walking or SwimState.Wading)
        {
            _audio.Play(AudioCueIds.Splash);
        }

        if (!frame.Moving || frame.Dead)
        {
            _stepTimer = 0f;
            _swimTimer = 0f;
            return;
        }

        if (inDeepWater)
        {
            _swimTimer -= dt;
            if (_swimTimer <= 0f)
            {
                _audio.Play(AudioCueIds.Swim);
                _swimTimer = 0.85f;
            }

            return;
        }

        if (!grounded)
        {
            return;
        }

        _stepTimer -= dt;
        if (_stepTimer <= 0f)
        {
            _audio.Play(WorldSoundCues.StepCue(frame.Biome, frame.Floor, frame.Swim));
            _stepTimer = frame.Sprinting ? 0.27f : 0.38f;
        }
    }

    // A meal and a swing are heard as they start; the hammer when it lands (ADR-135).
    private static bool IsHeard(in ActionState action, in ActionState before)
    {
        bool fresh = IsNewAction(in action, in before);
        if (ActAnimations.ActOf(action.Kind) != PlayerAct.Hammer)
        {
            return fresh;
        }

        float contact = ActPicture.ContactFraction(action.Kind, action.Mends);
        return action.IsActive && action.Progress >= contact && (fresh || before.Progress < contact);
    }

    private void UpdateEdges(in WorldSoundFrame frame)
    {
        ActionState action = frame.Action;
        ActionState before = _previous.Action;
        if (IsHeard(in action, in before) && WorldSoundCues.ActionCue(action.Kind, frame.Consumed, action.OnTile) is string actionCue)
        {
            _audio.Play(actionCue);
        }

        if (frame.Dead && !_previous.Dead)
        {
            _audio.Play(AudioCueIds.PlayerDeath);
            _audio.Play(AudioCueIds.DeathSting);
            _audio.PlayMusic(null, 1f);
            this.DesiredMusic = null;
        }

        if (_previous.Level > 0 && frame.Level > _previous.Level)
        {
            _audio.Play(AudioCueIds.LevelUp);
        }

        bool trading = frame.Modal == HudModalKind.Trade;
        if (frame.Gold != _previous.Gold)
        {
            if (trading)
            {
                _audio.Play(frame.Gold < _previous.Gold ? AudioCueIds.TradeBuy : AudioCueIds.TradeSell);
            }
            else if (frame.Gold > _previous.Gold)
            {
                _audio.Play(AudioCueIds.LootGold);
            }
        }

        if (frame.Diamonds > _previous.Diamonds)
        {
            _audio.Play(AudioCueIds.LootDiamond);
        }

        if (frame.BagItemCount > _previous.BagItemCount && frame.Modal == HudModalKind.None && frame.Gold == _previous.Gold)
        {
            _audio.Play(AudioCueIds.LootItem);
        }

        if (frame.Modal != _previous.Modal)
        {
            _audio.Play(frame.Modal == HudModalKind.None ? AudioCueIds.UiClose : AudioCueIds.UiOpen);
        }

        if (frame.PingSerial != _previous.PingSerial)
        {
            _audio.Play(AudioCueIds.UiNotify);
        }

        if (frame.EnchantSerial != _previous.EnchantSerial)
        {
            _audio.Play(AudioCueIds.EnchantRoll);
            _audio.Play(frame.EnchantSucceeded ? AudioCueIds.EnchantSuccess : AudioCueIds.EnchantFail);
        }

        if (frame.RepairSerial != _previous.RepairSerial)
        {
            _audio.Play(frame.RepairSucceeded ? AudioCueIds.Repair : AudioCueIds.UiError);
        }

        foreach (DoorMove door in frame.DoorsMoved.Span)
        {
            _audio.PlayAt(door.Opened ? AudioCueIds.DoorOpen : AudioCueIds.DoorClose, door.Position);
        }

        if (!string.Equals(frame.WorldId, _previous.WorldId, StringComparison.Ordinal))
        {
            bool airship = (frame.WorldKind == Carbon.Contracts.Common.WorldKind.TownHub || _previous.WorldKind == Carbon.Contracts.Common.WorldKind.TownHub) &&
                !ArenaWorlds.Contains(frame.WorldId) && !ArenaWorlds.Contains(_previous.WorldId);
            _audio.Play(airship ? AudioCueIds.Airship : AudioCueIds.Portal);
            _bossId = 0;
            _rememberedBossId = 0;
            _projectileCount = 0;
            _statusActorCount = 0;
            _remotesPrimed = false;
            _voices.Reset();
            _thunder.Clear();
            _bed = default;
        }

        if ((frame.LocalVisualEffects & ActorVisualEffectMask.Slimed) != 0 &&
            (_previous.LocalVisualEffects & ActorVisualEffectMask.Slimed) == 0)
        {
            _audio.Play(AudioCueIds.StatusSlimed);
        }

        if ((frame.LocalVisualEffects & ActorVisualEffectMask.WarHaste) != 0 &&
            (_previous.LocalVisualEffects & ActorVisualEffectMask.WarHaste) == 0)
        {
            _audio.Play(AudioCueIds.StatusWarHaste);
        }
    }

    // ADR-091: a warned strike landed; its thunder arrives later the farther it fell.
    // ADR-083: the cast is heard when it is seen: the float landing, the bite, the fish breaking out and the line
    // snapping. A nibble has no sound.
    private void UpdateFishing(in WorldSoundFrame frame, float dt)
    {
        FishingPhase now = frame.Fishing.Phase;
        FishingPhase before = _previous.Fishing.Phase;
        if (now == FishingPhase.Bite && before != FishingPhase.Bite)
        {
            _audio.PlayAt(AudioCueIds.Splash, frame.FloatPosition);
        }

        if (now == FishingPhase.Missed && before == FishingPhase.Bite)
        {
            _audio.PlayAt(AudioCueIds.FishingSnap, frame.PlayerPosition);
        }

        this.Await(ref _landsIn, now == FishingPhase.Waiting, before != now, frame.FloatLandsAfter, dt, AudioCueIds.FishingLand, frame.FloatPosition);
        this.Await(ref _breaksIn, now == FishingPhase.Caught, before != now, frame.FishBreaksAfter, dt, AudioCueIds.FishingLift, frame.FloatPosition);
    }

    // Plays a cue at its place so many seconds after its phase began, unless the phase ends first.
    private void Await(ref float left, bool holds, bool began, float after, float dt, string cue, Vector2 at)
    {
        if (!holds)
        {
            left = -1f;
            return;
        }

        left = began ? after : left > 0f ? MathF.Max(0f, left - dt) : left;
        if (left == 0f)
        {
            _audio.PlayAt(cue, at);
            left = -1f;
        }
    }

    private void UpdateThunder(in WorldSoundFrame frame, float dt)
    {
        _thunder.Update(_audio, dt);
        if (frame.LandedStrikes != _previous.LandedStrikes)
        {
            _thunder.Add(frame.StrikePosition, Vector2.Distance(frame.StrikePosition, frame.PlayerPosition) / frame.TileSize);
            _thunder.Update(_audio, 0f);
        }
    }

    private void UpdateHeartbeat(in WorldSoundFrame frame, float dt)
    {
        _lowHealth = LowHealthWarning.IsActive(_lowHealth, frame.Health, frame.MaxHealth, frame.Dead, frame.Modal != HudModalKind.None);
        if (!_lowHealth)
        {
            _beatTimer = 0f;
            return;
        }

        // Held a few frames at a time, so it ends by itself when the director stops running.
        _audio.Engine.HoldBedDuck(HeartbeatDuckDecibels, 0.25f);
        float period = LowHealthWarning.PeriodSeconds(frame.Health / frame.MaxHealth);
        _beatTimer = MathF.Min(_beatTimer - dt, period);
        if (_beatTimer <= 0f)
        {
            _audio.Play(AudioCueIds.Heartbeat);
            _beatTimer += period;
        }
    }

    private void UpdateLoops(in WorldSoundFrame frame)
    {
        _audio.Keep(_furnaceLoop, frame.HasLitFurnace, frame.FurnacePosition);
        _audio.Keep(_campfireLoop, frame.HasCampfire, frame.CampfirePosition);
        _audio.Keep(_rainLoop, frame.Rain > 0.15f && frame.WorldKind != Carbon.Contracts.Common.WorldKind.Dungeon, frame.PlayerPosition);
    }

    private void UpdateRemotes(in WorldSoundFrame frame, IReadOnlyList<RemoteEntityView> remotes)
    {
        int seen = 0;
        int seenStatus = 0;
        ulong boss = 0;
        float bossDistance = float.MaxValue;
        bool bossArrived = false;
        Vector2 bossPosition = default;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            _voices.Observe(in entity);
            if (entity.Kind == EntityKind.Projectile && seen < MaxTrackedProjectiles)
            {
                _seenIds[seen] = entity.NetworkId;
                _seenPositions[seen] = entity.Position;
                seen++;
                if (Array.IndexOf(_projectileIds, entity.NetworkId, 0, _projectileCount) < 0)
                {
                    _audio.PlayAt(AudioCueIds.ProjectileLaunch, entity.Position);
                }

                continue;
            }

            ActorVisualEffectMask audioVfx = entity.VisualEffects & (ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste);
            if (audioVfx != ActorVisualEffectMask.None && seenStatus < MaxTrackedStatusActors)
            {
                _seenStatusIds[seenStatus] = entity.NetworkId;
                _seenStatusMasks[seenStatus] = audioVfx;
                seenStatus++;

                if (_remotesPrimed)
                {
                    ActorVisualEffectMask prevMask = ActorVisualEffectMask.None;
                    int prevIdx = Array.IndexOf(_statusActorIds, entity.NetworkId, 0, _statusActorCount);
                    if (prevIdx >= 0)
                    {
                        prevMask = _statusActorMasks[prevIdx];
                    }

                    if ((audioVfx & ActorVisualEffectMask.WarHaste) != 0 &&
                        (prevMask & ActorVisualEffectMask.WarHaste) == 0)
                    {
                        _audio.PlayAt(AudioCueIds.StatusWarHaste, entity.Position);
                    }

                    if ((audioVfx & ActorVisualEffectMask.Slimed) != 0 &&
                        (prevMask & ActorVisualEffectMask.Slimed) == 0)
                    {
                        _audio.PlayAt(AudioCueIds.StatusSlimed, entity.Position);
                    }
                }
            }

            if (entity.Kind == EntityKind.Monster && entity.Rank == MonsterRank.Boss && entity.CurrentHealth > 0f)
            {
                float distance = Vector2.Distance(entity.Position, frame.PlayerPosition);
                _bossVoice.Observe(in entity, entity.Position, distance < BossEngageDistance);
                if (entity.CurrentHealth < entity.MaxHealth && distance < BossEngageDistance && distance < bossDistance)
                {
                    boss = entity.NetworkId;
                    bossDistance = distance;
                    bossPosition = entity.Position;
                    bossArrived = BossEntranceVoice.Arrived(in entity);
                }
            }
        }

        for (int i = 0; i < _projectileCount; i++)
        {
            if (Array.IndexOf(_seenIds, _projectileIds[i], 0, seen) < 0)
            {
                _audio.PlayAt(AudioCueIds.ProjectileImpact, _projectilePositions[i]);
            }
        }

        Array.Copy(_seenIds, _projectileIds, seen);
        Array.Copy(_seenPositions, _projectilePositions, seen);
        _projectileCount = seen;

        Array.Copy(_seenStatusIds, _statusActorIds, seenStatus);
        Array.Copy(_seenStatusMasks, _statusActorMasks, seenStatus);
        _statusActorCount = seenStatus;
        _remotesPrimed = true;

        // A boss seen arriving has roared already; one that was there all along roars at its first wound.
        if (boss != 0 && boss != _bossId && !bossArrived)
        {
            _audio.PlayAt(AudioCueIds.BossRoar, bossPosition);
        }

        _bossId = boss;
        if (boss != 0)
        {
            _rememberedBossId = boss;
            _rememberedBossSeconds = BossMemorySeconds;
        }
    }

    private void UpdateBeds(in WorldSoundFrame frame, float dt)
    {
        BiomeKind biome = _bed.Follow(frame.Biome, dt);
        string ambience = WorldSoundCues.AmbienceCue(biome, frame.Night);
        if (!string.Equals(ambience, this.DesiredAmbience, StringComparison.Ordinal))
        {
            this.DesiredAmbience = ambience;
            _audio.PlayAmbience(ambience);
        }

        if (frame.Dead)
        {
            return;
        }

        string music = _audio.CombatMusic && _bossId != 0 ? AudioCueIds.MusicBoss
            : _audio.CombatMusic && _combatTimer > 0f ? AudioCueIds.MusicCombat
            : WorldSoundCues.ExplorationMusic(frame.WorldKind, biome, frame.Night);
        if (!string.Equals(music, this.DesiredMusic, StringComparison.Ordinal))
        {
            this.DesiredMusic = music;
            _audio.PlayMusic(music, music == AudioCueIds.MusicBoss ? 1.2f : 3f);
        }
    }
}
