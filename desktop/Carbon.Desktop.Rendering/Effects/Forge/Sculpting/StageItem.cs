// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>
/// The item on the anvil: its picture at one forge level, read again only when the item or the level changes, with the
/// wear, the pieces and the crack cut from it.
/// </summary>
internal sealed class StageItem
{
    private CompiledItemVectorArt? _art;
    private byte _level;

    /// <summary>Gets the art read, or null for an empty anvil.</summary>
    public CompiledItemVectorArt? Art => _art;

    public ItemCells Cells { get; } = new();

    public ItemPieces Pieces { get; } = new();

    public Scratches Scratches { get; } = new();

    public CrackPath Crack { get; } = new();

    /// <summary>Reads <paramref name="art"/> at <paramref name="level"/>, unless it is read already.</summary>
    public void Show(CompiledItemVectorArt? art, byte level)
    {
        if (ReferenceEquals(art, _art) && level == _level)
        {
            return;
        }

        _art = art;
        _level = level;
        if (art is null)
        {
            this.Cells.Clear();
        }
        else
        {
            ItemRasterizer.Rasterize(this.Cells, art, level);
        }

        this.Pieces.Cut(this.Cells);
        this.Scratches.Carve(this.Cells);
        this.Crack.Trace(this.Cells);
    }

    /// <summary>The ring around the item: its enchant aura, else its forge rim, else nothing.</summary>
    public static ColorRgba RimOf(byte level, EnchantGlow glow, float time, in StageStyle style)
    {
        float clock = style.StillRim ? 0f : time;
        if (glow.Lines > 0)
        {
            return SmithMath.Fade(EnchantAuraStyles.GetColour(glow.Kind, clock), EnchantAuraStyles.GetIntensity(glow.Lines));
        }

        if (level == 0)
        {
            return default;
        }

        ref readonly EnhancementTierStyle tier = ref EnhancementTierStyles.Get(level);
        byte alpha = ForgeRim.AlphaAt(in tier, clock);
        return alpha == 0 ? default : tier.Accent.WithAlpha(alpha);
    }
}
