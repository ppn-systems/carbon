// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>A scrap of cloud left where a flyer passed.</summary>
/// <param name="At">Where it hangs, in the world.</param>
/// <param name="Born">The animation clock when it was left.</param>
internal readonly record struct Wisp(Vector2 At, float Born);
