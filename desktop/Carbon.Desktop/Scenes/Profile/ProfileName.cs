// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>The name of a hero on its form: its field, what the field says about it and the keeping of the choice.</summary>
internal sealed class ProfileName
{
    private const float RejectedSeconds = 3f;

    private readonly HeroForm _form;
    private float _rejectedFor;
    private string? _unwritten;
    private bool _saveAttempted;

    public ProfileName(HeroForm form)
    {
        _form = form ?? throw new ArgumentNullException(nameof(form));
        this.Field = new MenuTextField(
            GameText.Get("character.field.name"),
            GameText.Get("character.hint.name"),
            form.Name,
            isPassword: false,
            maxLength: AccountRules.MaxCharacterName)
        {
            CharacterTransform = AccountRules.NormalizeCharacterNameChar,
            CharacterFilter = AccountRules.IsCharacterNameChar,
            Icon = MenuFieldIcon.Character,
        };
    }

    /// <summary>Gets the name field.</summary>
    public MenuTextField Field { get; }

    /// <summary>Starts over as the screen is entered: the field not typed in and nothing held against the name.</summary>
    public void Open()
    {
        this.Field.IsFocused = false;
        _saveAttempted = false;
        _unwritten = null;
        this.Judge();
    }

    public void Advance(float dt) => _rejectedFor = MathF.Max(0f, _rejectedFor - dt);

    /// <summary>Types <paramref name="ch"/> into the field, if the field is typed in.</summary>
    public void Type(char ch)
    {
        if (this.Field.IsFocused && !this.Field.AppendChar(ch))
        {
            _rejectedFor = RejectedSeconds;
        }
    }

    /// <summary>
    /// Keeps this name and <paramref name="look"/>; returns <see langword="false"/> when the name cannot be used, and keeps
    /// nothing then, or when the form could not write them down.
    /// </summary>
    public bool TrySave(CharacterLook look)
    {
        _saveAttempted = true;
        if (AccountRules.CharacterNameError(this.Field.Text) is not null)
        {
            return false;
        }

        bool written = _form.Keep(this.Field.Text, look);
        _unwritten = written ? null : this.Field.Text;
        return written;
    }

    /// <summary>Makes the field say how the name stands.</summary>
    public void Judge()
    {
        string? error = AccountRules.CharacterNameError(this.Field.Text);
        if (_rejectedFor > 0f)
        {
            this.Field.SetFeedback(FieldFeedback.Error, GameText.Get("character.name.chars"));
        }
        else if (_form.Refusal is { Length: > 0 } refusal && string.Equals(_form.Name, this.Field.Text, StringComparison.Ordinal))
        {
            this.Field.SetFeedback(FieldFeedback.Error, refusal);
        }
        else if (string.Equals(_unwritten, this.Field.Text, StringComparison.Ordinal))
        {
            this.Field.SetFeedback(FieldFeedback.Error, GameText.Get("character.name.not_saved"));
        }
        else if (error is not null && _saveAttempted)
        {
            this.Field.SetFeedback(FieldFeedback.Error, GameText.Get(error));
        }
        else if (error is null)
        {
            this.Field.SetFeedback(FieldFeedback.Success, GameText.Get("character.name.ok"));
        }
        else
        {
            this.Field.SetFeedback(FieldFeedback.None, string.Empty);
        }
    }
}
