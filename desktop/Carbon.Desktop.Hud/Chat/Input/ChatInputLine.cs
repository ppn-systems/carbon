// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Chat.Input;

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

    /// <summary>Gets how many keys the open line has taken; the caret stands lit while it grows.</summary>
    public int KeysTaken { get; private set; }

    /// <summary>Opens the line.</summary>
    public void Open() => this.IsTyping = true;

    /// <summary>Types a character at the caret of the open line.</summary>
    /// <returns><see langword="true"/> when the input changed.</returns>
    public bool Insert(char ch) => this.TakesKey() && this.Edited(draft.Insert(ch));

    /// <summary>Applies an editing key to the open line.</summary>
    /// <returns><see langword="true"/> when the input changed; moving the caret does not change it.</returns>
    public bool Press(EditingKeyPress press)
    {
        if (!this.TakesKey())
        {
            return false;
        }

        switch (press.Key)
        {
            case EditingKey.Backspace:
                return this.Edited(draft.EraseBefore());
            case EditingKey.Delete:
                return this.Edited(draft.EraseAfter());
            case EditingKey.Left:
                draft.MoveLeft(press.Control);
                break;
            case EditingKey.Right:
                draft.MoveRight(press.Control);
                break;
            case EditingKey.Home:
                draft.MoveHome();
                break;
            case EditingKey.End:
                draft.MoveEnd();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(press), press.Key, "Not an editing key.");
        }

        return false;
    }

    /// <summary>Replaces the text of the open line without discarding active history navigation.</summary>
    public void Replace(string text)
    {
        if (this.TakesKey())
        {
            draft.Replace(text);
        }
    }

    /// <summary>Takes a completed line and its caret, when it fits; that ends the browsing of the history.</summary>
    public void Complete(string text, int caret)
    {
        if (this.TakesKey())
        {
            _ = this.Edited(draft.TryReplace(text, caret));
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

    private bool TakesKey()
    {
        if (this.IsTyping)
        {
            this.KeysTaken++;
        }

        return this.IsTyping;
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
