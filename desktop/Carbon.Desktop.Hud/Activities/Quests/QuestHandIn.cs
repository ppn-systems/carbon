// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>
/// The moment a finished letter is seen finished: the book remembers the quest it asked to hand in, and once the server's
/// count of finished quests passes it, keeps that letter on the page for a while. A quest skipped, or one finished while
/// nothing was asked, has no moment.
/// </summary>
internal sealed class QuestHandIn
{
    private readonly HandInMoment _moment = new();
    private int _asked;
    private int _shown;

    /// <summary>Gets the finished quest that stays on the page, or <see langword="null"/>.</summary>
    public int? Shown => _moment.Running ? _shown : null;

    /// <summary>Gets when the moment started, in the window's seconds.</summary>
    public float Since => _moment.Since;

    /// <summary>Takes that <paramref name="quest"/> was asked to be handed in.</summary>
    public void Asked(int quest)
    {
        _asked = quest;
        _moment.Ask();
    }

    /// <summary>Takes that the quest is given up, so its passing is no hand-in.</summary>
    public void Forget() => _moment.Forget();

    /// <summary>Follows the server's count once a frame.</summary>
    public void Follow(int completed, float time)
    {
        _moment.Follow(time);
        if (_moment.Asking && completed > _asked)
        {
            _shown = _asked;
            _moment.Answer(took: true, time);
        }
    }

    /// <summary>Ends the moment before its time.</summary>
    public void End() => _moment.End();

    /// <summary>Forgets everything: the book is opened anew.</summary>
    public void Reset() => _moment.Reset();
}
