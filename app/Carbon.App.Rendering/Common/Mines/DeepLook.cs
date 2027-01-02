// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Rendering.Common.Mines;

/// <summary>The look of one region of the underworld.</summary>
/// <param name="Wall">The face of its rock.</param>
/// <param name="Air">The light its air gives where no lamp reaches.</param>
internal sealed record DeepLook(WallStyle Wall, Vector3 Air);
