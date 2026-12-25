// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Each act has one picture, and only a hammer on a tile is heard as building (ADR-135).</summary>
public sealed class ActPictureTests
{
    [Fact]
    public void EveryActButASwing_HasAPictureThatLeadsBackToIt()
    {
        foreach (PlayerAct act in Enum.GetValues<PlayerAct>())
        {
            if (act is not (PlayerAct.None or PlayerAct.Swing))
            {
                ActAnimations.ActOf(ActAnimations.KindOf(act)).Should().Be(act);
            }
        }
    }

    [Fact]
    public void AHammer_IsHeardAsBuildingOnATileOnly()
    {
        WorldSoundCues.ActionCue(ActionAnimationKind.Hammer, ConsumedSound.Silent, onTile: true).Should().Be(AudioCueIds.BuildPlace);
        WorldSoundCues.ActionCue(ActionAnimationKind.Hammer, ConsumedSound.Silent, onTile: false).Should().BeNull();
    }
}
