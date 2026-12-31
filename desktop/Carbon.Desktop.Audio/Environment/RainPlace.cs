// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Environment;

/// <summary>Where the hero stands, as far as the sound of the rain goes.</summary>
public enum RainPlace : byte
{
    /// <summary>Under the sky.</summary>
    OpenSky = 0,

    /// <summary>Under a roof, where the rain is softer.</summary>
    Roof,

    /// <summary>In a land of snow, where nothing of it is heard.</summary>
    SnowLand,
}
