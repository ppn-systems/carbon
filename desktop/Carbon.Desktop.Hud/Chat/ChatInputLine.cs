// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The life of the input line: open or not, edited, taken or dropped. What opening it means for the rest of the chat is
/// <see cref="ChatPanelState"/>'s to decide.
/// </summary>
/// <param name="draft">The letters.</param>
/// <param name="history">The history an edit or the end of the line stops browsing.</param>
internal sealed class ChatInputLine(ChatDraft draft, ChatHistoryBuffer history)
{
    /// <summary>Gets whether the player is typing (the panel captures the keyboard).</summary>
    public bool IsTyping { get; private set; }

    /// <summary>Gets how often a message was too long to send; the HUD says why each time it grows.</summary>
    public int TooLongRefusals { get; private set; }

    /// <summary>Opens the line.</summary>
    public void Open() => this.IsTyping = true;

    /// <summary>Appends a typed character to the open line.</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool Append(char ch) => this.IsTyping && this.Edited(draft.Append(ch));

    /// <summary>Deletes the last typed letter of the open line.</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool Backspace() => this.IsTyping && this.Edited(draft.RemoveLast());

    /// <summary>Replaces the text of the open line without discarding active history navigation.</summary>
    public void Replace(string text)
    {
        if (this.IsTyping)
        {
            draft.Replace(text);
        }
    }

    /// <summary>Counts a message that was too long to send.</summary>
    public void CountTooLong() => this.TooLongRefusals++;

    /// <summary>Stops typing and drops the typed text.</summary>
    public void Cancel()
    {
        this.IsTyping = false;
        draft.Clear();
        history.ResetNavigation();
    }

    /// <summary>Takes the typed text and stops typing.</summary>
    /// <returns>The text.</returns>
    public string Take()
    {
        string text = draft.Text;
        this.Cancel();
        return text;
    }

    // An edit by hand ends the browsing of the history.
    private bool Edited(bool changed)
    {
        if (changed)
        {
            history.ResetNavigation();
        }

        return changed;
    }
}
