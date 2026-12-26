// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Quests;

/// <summary>
/// The moment a finished letter is seen finished: the book remembers the quest it asked to hand in, and once the server's
/// count of finished quests passes it, keeps that letter on the page for a while. A quest skipped, or one finished while
/// nothing was asked, has no moment.
/// </summary>
internal sealed class QuestHandIn
{
    /// <summary>How long the finished letter stays.</summary>
    public const float Seconds = 1.2f;

    private int? _asked;
    private int? _shown;
    private float _since;

    /// <summary>Gets the finished quest that stays on the page, or <see langword="null"/>.</summary>
    public int? Shown => _shown;

    /// <summary>Gets when the moment started, in the window's seconds.</summary>
    public float Since => _since;

    /// <summary>Takes that <paramref name="quest"/> was asked to be handed in.</summary>
    public void Asked(int quest) => _asked = quest;

    /// <summary>Takes that the quest is given up, so its passing is no hand-in.</summary>
    public void Forget() => _asked = null;

    /// <summary>Follows the server's count once a frame.</summary>
    public void Follow(int completed, float time)
    {
        if (_asked is { } asked && completed > asked)
        {
            _asked = null;
            _shown = asked;
            _since = time;
        }

        if (_shown is not null && time - _since >= Seconds)
        {
            _shown = null;
        }
    }

    /// <summary>Ends the moment before its time.</summary>
    public void End() => _shown = null;

    /// <summary>Forgets everything: the book is opened anew.</summary>
    public void Reset()
    {
        _asked = null;
        _shown = null;
    }
}
