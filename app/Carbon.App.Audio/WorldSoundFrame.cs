// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Tracking;

namespace Carbon.App.Audio;

/// <summary>
/// One frame of the world as it is heard (ADR-057): a small value for each subject. The probe fills it from the session
/// and the director only compares it with the frame before, so a voice never reaches the session.
/// </summary>
public record struct WorldSoundFrame
{
    /// <summary>Gets or sets the listener (camera centre) in world pixels.</summary>
    public Vector2 Listener { get; set; }

    /// <summary>Gets or sets how the hero stands, moves and uses their hands.</summary>
    public HeroStance Stance { get; set; }

    /// <summary>Gets or sets the hero's health.</summary>
    public HeroHealth Health { get; set; }

    /// <summary>Gets or sets what the hero has won.</summary>
    public HeroPurse Purse { get; set; }

    /// <summary>Gets or sets the open window and the results answered to the hero.</summary>
    public WindowResults Results { get; set; }

    /// <summary>Gets or sets the world around the hero.</summary>
    public Surroundings Around { get; set; }

    /// <summary>Gets or sets the line in the water.</summary>
    public WaterLine Line { get; set; }

    /// <summary>Gets or sets the fireworks in the sky, valid until the probe reads again.</summary>
    public ReadOnlyMemory<FireworkView> Fireworks { get; set; }

    /// <summary>Gets or sets the charges burning and going off, valid until the probe reads again.</summary>
    public ReadOnlyMemory<ChargeView> Charges { get; set; }

    /// <summary>Gets or sets what the hero has had made.</summary>
    public MadeGoods Made { get; set; }

    /// <summary>Gets or sets what is heard of the dread of the underworld.</summary>
    public DreadView Dread { get; set; }

    /// <summary>Gets or sets where the deep shaft of the mine the hero is in stands; <see langword="null"/> elsewhere.</summary>
    public Vector2? Shaft { get; set; }

    /// <summary>Gets or sets the others near the camera, nearest first, valid until the probe reads again.</summary>
    public ReadOnlyMemory<Passer> Passers { get; set; }
}
