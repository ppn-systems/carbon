// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>What one frame of the stage is drawn from.</summary>
/// <param name="Stage">The stage on the canvas.</param>
/// <param name="Item">The item on the anvil, or null for an empty anvil.</param>
/// <param name="Level">The item's forge level as the bag holds it now.</param>
/// <param name="Glow">The item's enchant aura.</param>
/// <param name="Time">The HUD clock in seconds.</param>
/// <param name="Style">The player's settings.</param>
internal readonly record struct SmithStageFrame(
    RectangleF Stage,
    CompiledItemVectorArt? Item,
    byte Level,
    EnchantGlow Glow,
    float Time,
    StageStyle Style);
