// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Audio.Backend;
using FluentAssertions;
using Silk.NET.OpenAL.Extensions.Enumeration;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class DeviceListTests
{
    // What OpenAL Soft answers: the basic list (0x1005) names the library, the full one (0x1013) the outputs.
    private static string[] Answer(GetEnumerationContextStringList list) =>
        (int)list == 0x1013 ? ["OpenAL Soft on Speakers", "OpenAL Soft on Headphones"] : ["OpenAL Soft"];

    [Fact]
    public void ReadDeviceList_EnumerateAllPresent_ListsEveryOutput() =>
        OpenAlAudioBackend.ReadDeviceList(enumeratesAll: true, Answer).Should().Equal("OpenAL Soft on Speakers", "OpenAL Soft on Headphones");

    [Fact]
    public void ReadDeviceList_EnumerateAllMissing_KeepsTheBasicList() =>
        OpenAlAudioBackend.ReadDeviceList(enumeratesAll: false, Answer).Should().Equal("OpenAL Soft");
}
