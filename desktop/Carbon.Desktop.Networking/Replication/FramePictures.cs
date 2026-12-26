// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// The pictures a frame draws of the others: where each is sampled, what it is called and whether its loot is still
/// somebody else's. The list is rebuilt only after the figures or the language change.
/// </summary>
internal sealed class FramePictures
{
    // The length a view gives for a figure that has not swung yet.
    private const float IdleSwingSeconds = 0.30f;

    private readonly RemoteViewBuffer _viewsA = new();
    private readonly RemoteViewBuffer _viewsB = new();
    private readonly ReplicatedWorld _world;
    private readonly ServerClock _clock;
    private readonly LocalAvatar _avatar;
    private IReadOnlyList<RemoteEntityView> _views = [];
    private int _builtRevision = -1;
    private int _textVersion;

    /// <summary>Initializes pictures of nobody.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="clock">The server clock.</param>
    /// <param name="avatar">The local avatar, whose own loot is not locked.</param>
    public FramePictures(ReplicatedWorld world, ServerClock clock, LocalAvatar avatar)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    }

    /// <summary>Gets the other entities as the frame draws them.</summary>
    public IReadOnlyList<RemoteEntityView> Views
    {
        get
        {
            lock (_world.Gate)
            {
                ILocalizer text = GameText.Current;
                if (_builtRevision == _world.Entities.Revision && _textVersion == text.Version)
                {
                    return _views;
                }

                // Alternate between two buffers so the list returned last time is not rewritten under its reader.
                RemoteViewBuffer target = ReferenceEquals(_views, _viewsA) ? _viewsB : _viewsA;
                target.Clear();
                double renderTime = _clock.RenderTime;
                foreach (RemoteEntityState figure in _world.Entities)
                {
                    target.Add(this.Build(figure, text, renderTime));
                }

                _views = target;
                _builtRevision = _world.Entities.Revision;
                _textVersion = text.Version;
                return _views;
            }
        }
    }

    /// <summary>Gets one figure's picture as it stands now; under the world lock.</summary>
    public RemoteEntityView OfLocked(RemoteEntityState figure) => this.Build(figure, GameText.Current, _clock.RenderTime);

    /// <summary>Copies the monsters that are playing their death.</summary>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination)
    {
        lock (_world.Gate)
        {
            return _world.Entities.CopyDyingTo(destination);
        }
    }

    private RemoteEntityView Build(RemoteEntityState s, ILocalizer text, double renderTime)
    {
        // A projectile is drawn at the newest time: delayed, it would hit before it is seen to arrive.
        double sampleTime = s.Kind == EntityKind.Projectile ? _clock.Time : renderTime;
        TransformSnapshot sampled = s.Motion.Interpolation.Count > 0
            ? s.Motion.Interpolation.Sample(sampleTime, maxExtrapolationSeconds: 0.1f)
            : new TransformSnapshot(0.0, s.Motion.Position, s.Motion.Velocity);
        Vector2 viewPos = s.Motion.Interpolation.Count > 0 ? sampled.Position : s.Motion.Position;
        Vector2 viewVel = s.Motion.Interpolation.Count > 0 ? sampled.Velocity : s.Motion.Velocity;
        float viewJumpHeight = s.Motion.Interpolation.Count > 0 ? sampled.JumpHeight : s.Motion.JumpHeight;

        return new RemoteEntityView(
            s.NetworkId,
            s.Kind,
            s.NameKey is not null && text.TryGet(s.NameKey, out string localizedName) ? localizedName : s.Name,
            viewPos,
            viewVel,
            s.Radius,
            s.CurrentHealth,
            s.MaxHealth,
            s.ArchetypeId,
            s.Regard?.Facing(s.Motion.FacingDir) ?? s.Repose?.Facing(s.Motion.FacingDir) ?? s.Motion.FacingDir,
            s.Action.RemainingSeconds,
            s.Action.DurationSeconds > 0f ? s.Action.DurationSeconds : IdleSwingSeconds,
            s.HitFlashTimer,
            s.Outfit.HeadId,
            s.Outfit.ChestId,
            s.Outfit.LegsId,
            s.Outfit.FeetId,
            s.Outfit.WeaponId,
            s.Level,
            s.LootCount,
            s.Outfit.WeaponUpgradeLevel,
            s.Action.Kind,
            s.Attack.View(),
            s.LootCurrency,
            this.IsLootLockedForLocalPlayer(s),
            s.Action.ComboStep,
            s.Look,
            s.Rank,
            viewJumpHeight,
            s.SpawnAgeSeconds,
            s.Outfit.WeaponEnchantLines,
            s.Outfit.Armor,
            s.VisualEffects,
            s.Power,
            s.ImpactDistance,
            s.Arrival.Seconds,
            s.ActItemId,
            s.Repose?.Posture ?? default,
            s.Cast,
            SilentAct: s.SilentAct,
            IsHostile: s.IsHostile);
    }

    /// <summary>Gets whether ground loot <paramref name="s"/> is still reserved for another player (ADR-019); the server decides.</summary>
    private bool IsLootLockedForLocalPlayer(RemoteEntityState s) =>
        s.LootOwnerNetworkId != 0UL && s.LootOwnerNetworkId != _avatar.NetworkId && s.LootProtectionRemaining > 0f;
}
