// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Generators;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>Tells what the land of a local world will grow from, before the world is made.</summary>
public interface ILandSettings
{
    /// <summary>
    /// Gets the settings the local server will grow the land below Skyhaven with for a world of <paramref name="seed"/>,
    /// or <see langword="null"/> when there is no such land to show. Reads files: not for the frame.
    /// </summary>
    WorldGenerationConfig? Below(ulong seed);
}
