// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class DoorVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_OneOpensAndOneShuts_PlaysBothCues() =>
        this.Moved(new DoorMove(Vector2.Zero, true), new DoorMove(Vector2.One, false)).Should().Equal("door_open", "door_close");

    private string[] Moved(params DoorMove[] doors)
    {
        new DoorVoice(_stage.Audio).Update(doors);
        return _stage.Heard();
    }
}
