// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>A star of a flight's night.</summary>
/// <param name="X">Column.</param>
/// <param name="Y">Row.</param>
/// <param name="Size">How large it is drawn.</param>
/// <param name="Twinkles">Whether it brightens and dims.</param>
internal readonly record struct FlightStar(int X, int Y, StarSize Size, bool Twinkles);
