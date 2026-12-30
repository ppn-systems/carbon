// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class ResultsVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_AnEnchantAndAWindow_AreHeardInThatOrder()
    {
        ResultsVoice voice = new(_stage.Audio);
        WindowResults before = default;

        voice.Update(before with { Open = true, WindowSerial = 1, EnchantSerial = 1, Enchanted = true }, before);
        string[] changed = _stage.Heard();
        voice.Update(before, before);

        changed.Should().Equal("open", "enchant_roll", "enchant_success");
        _stage.Heard().Should().BeEmpty();
    }
}
