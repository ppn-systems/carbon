// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// What the chosen recipe made since it was chosen: the number the player has of its result is followed, and a rise is
/// shown for <see cref="RiseSeconds"/>.
/// </summary>
internal sealed class CraftResult
{
    public const float RiseSeconds = 0.5f;

    private uint _recipe;
    private int _owned;
    private int _rise;
    private float _rose = float.NegativeInfinity;

    /// <summary>Forgets what was followed: the window was opened.</summary>
    public void Forget() => _recipe = 0U;

    /// <summary>
    /// Takes that the player has <paramref name="owned"/> of what <paramref name="recipeId"/> makes, and gets whether the
    /// thing on the stage came or grew.
    /// </summary>
    public bool Follow(uint recipeId, int owned, float time)
    {
        bool chosen = recipeId != _recipe;
        int more = chosen ? 0 : owned - _owned;
        _recipe = recipeId;
        _owned = owned;
        if (chosen)
        {
            _rose = float.NegativeInfinity;
        }
        else if (more > 0)
        {
            _rise = this.Rise(time) + more;
            _rose = time;
        }

        return chosen || more > 0;
    }

    /// <summary>Gets the rise to show, 0 for none.</summary>
    public int Rise(float time) => time - _rose < RiseSeconds ? _rise : 0;

    /// <summary>Gets the seconds since the number rose.</summary>
    public float Since(float time) => time - _rose;
}
