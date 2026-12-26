// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>The names under which a tree fades before the hero.</summary>
internal static class SightKeys
{
    /// <summary>Gets the name of the trunk or the crown of a tree: trees do not move, so where one stands names it.</summary>
    public static ulong Of(in MapProp prop, bool trunk) =>
        (((ulong)BitConverter.SingleToUInt32Bits(prop.WorldPositionX) << 32) ^
            ((ulong)BitConverter.SingleToUInt32Bits(prop.WorldPositionY) << 1) ^ (trunk ? 1UL : 0UL)) | (1UL << 63);
}
