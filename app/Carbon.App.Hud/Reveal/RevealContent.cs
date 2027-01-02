// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// What one reveal shows, and all a feature hands over to have it: the picture of what is opened, its name, the things
/// won and the pictures that roll past. The things are kept with the rarest last, which is the one shown last and with
/// the most light.
/// </summary>
internal sealed class RevealContent
{
    /// <summary>The most things one reveal shows.</summary>
    public const int MostPrizes = 8;

    private readonly RevealPrize[] _prizes;
    private readonly byte[] _rarities;
    private readonly ushort[] _passing;

    /// <summary>Initializes a new instance of the <see cref="RevealContent"/> class.</summary>
    /// <param name="source">The item whose picture stands in the middle before it bursts.</param>
    /// <param name="title">Its name, already in the player's language.</param>
    /// <param name="prizes">What was won, one to <see cref="MostPrizes"/> things; more are left out.</param>
    /// <param name="rarityOf">How rare an item is, as a number that grows with rarity.</param>
    /// <param name="passing">The items whose pictures roll past; may be empty. Never a chance.</param>
    /// <param name="repeat">Asks for the next draw, for a feature that can.</param>
    public RevealContent(
        ushort source, string title, ReadOnlySpan<RevealPrize> prizes, Func<ushort, byte> rarityOf, ReadOnlySpan<ushort> passing,
        IRevealRepeat? repeat = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(rarityOf);
        if (prizes.IsEmpty)
        {
            throw new ArgumentException("A reveal shows at least one thing.", nameof(prizes));
        }

        this.Source = source;
        this.Title = title;
        this.Repeat = repeat;
        _passing = passing.ToArray();
        int count = Math.Min(prizes.Length, MostPrizes);
        _prizes = new RevealPrize[count];
        _rarities = new byte[count];

        // By rarity, and as the server told them among equals.
        for (int i = 0; i < count; i++)
        {
            byte rarity = rarityOf(prizes[i].ItemId);
            int at = i;
            while (at > 0 && _rarities[at - 1] > rarity)
            {
                _prizes[at] = _prizes[at - 1];
                _rarities[at] = _rarities[at - 1];
                at--;
            }

            _prizes[at] = prizes[i];
            _rarities[at] = rarity;
        }
    }

    /// <summary>Gets the item whose picture stands in the middle before it bursts.</summary>
    public ushort Source { get; }

    /// <summary>Gets its name.</summary>
    public string Title { get; }

    /// <summary>Gets what asks for the next draw, if the feature can.</summary>
    public IRevealRepeat? Repeat { get; }

    /// <summary>Gets what was won, the rarest last.</summary>
    public ReadOnlySpan<RevealPrize> Prizes => _prizes;

    /// <summary>Gets the items whose pictures roll past.</summary>
    public ReadOnlySpan<ushort> Passing => _passing;

    /// <summary>How rare the thing at <paramref name="index"/> of <see cref="Prizes"/> is.</summary>
    public byte RarityAt(int index) => _rarities[index];
}
