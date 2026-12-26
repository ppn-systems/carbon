// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>The name of the local hero: its field, what the field says about it and the saving of the profile.</summary>
internal sealed class ProfileName
{
    private const float RejectedSeconds = 3f;

    private readonly HeroStore _heroes;
    private float _rejectedFor;
    private bool _saveAttempted;

    public ProfileName(HeroStore heroes)
    {
        _heroes = heroes ?? throw new ArgumentNullException(nameof(heroes));
        this.Field = new MenuTextField(
            GameText.Get("character.field.name"),
            GameText.Get("character.hint.name"),
            _heroes.Profile.Name,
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
    /// Saves the profile with this name and <paramref name="look"/>; a name that cannot be used takes the focus
    /// instead.
    /// </summary>
    public bool TrySave(CharacterLook look)
    {
        _saveAttempted = true;
        if (AccountRules.CharacterNameError(this.Field.Text) is not null)
        {
            this.Field.IsFocused = true;
            return false;
        }

        _heroes.Profile.Name = this.Field.Text;
        _heroes.Profile.Look = look;
        _heroes.Save(_heroes.Profile);
        return true;
    }

    /// <summary>Makes the field say how the name stands.</summary>
    public void Judge()
    {
        string? error = AccountRules.CharacterNameError(this.Field.Text);
        if (_rejectedFor > 0f)
        {
            this.Field.SetFeedback(FieldFeedback.Error, GameText.Get("character.name.chars"));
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
