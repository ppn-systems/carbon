// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class ActVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_ASwingThatGoesOn_IsHeardOnce()
    {
        ActVoice voice = new(_stage.Audio);
        HeroStance idle = new() { Action = ActionState.None };
        HeroStance swinging = idle with { Action = new ActionState(ActionAnimationKind.SwordSlash, 0.4f, 0.4f, Vector2.UnitX, 0U, 0) };
        HeroStance later = idle with { Action = swinging.Action with { RemainingSeconds = 0.3f } };

        voice.Update(swinging, idle);
        voice.Update(later, swinging);

        _stage.Heard().Should().ContainSingle().Which.Should().StartWith("swing_sword");
    }
}
