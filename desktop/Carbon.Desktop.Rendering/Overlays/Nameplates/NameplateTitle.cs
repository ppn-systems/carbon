// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>The strings of one plate with their measured sizes.</summary>
internal sealed class NameplateTitle
{
    private BitmapFont? _nameFont;
    private BitmapFont? _realmFont;

    public NameplateTitleKey Key { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the word before the name: a player's guild tag or a monster's level ("Lv.12"), or empty.</summary>
    public string Lead { get; private set; } = string.Empty;

    /// <summary>Gets the title row: a player's realm or title, or what a smith within reach offers; else empty.</summary>
    public string Realm { get; private set; } = string.Empty;

    public float NameWidth { get; private set; }

    public float LeadWidth { get; private set; }

    public float RealmWidth { get; private set; }

    public float LineHeight { get; private set; }

    public float RealmHeight { get; private set; }

    public void Refresh(in NameplateTitleKey key, BitmapFont nameFont, BitmapFont realmFont)
    {
        bool textChanged = this.Key != key;
        if (textChanged)
        {
            this.Key = key;
            this.Build(in key);
        }

        if (textChanged || !ReferenceEquals(_nameFont, nameFont) || !ReferenceEquals(_realmFont, realmFont))
        {
            _nameFont = nameFont;
            _realmFont = realmFont;
            TextMeasureOutcome name = nameFont.MeasureString(this.Name, TextLayoutOptions.Default, 1f);
            this.NameWidth = name.Width;
            this.LineHeight = name.Height;
            this.LeadWidth = this.Lead.Length > 0 ? nameFont.MeasureString(this.Lead, TextLayoutOptions.Default, 1f).Width : 0f;
            TextMeasureOutcome realm = this.Realm.Length > 0 ? realmFont.MeasureString(this.Realm, TextLayoutOptions.Default, 1f) : default;
            this.RealmWidth = realm.Width;
            this.RealmHeight = realm.Height;
        }
    }

    private void Build(in NameplateTitleKey key)
    {
        // ADR-060: a guild member's tag goes before the name.
        this.Name = key.Name;
        this.Lead = key.GuildTag.Length > 0 ? $"[{key.GuildTag}]"
            : key.Kind == EntityKind.Monster && key.Level > 0 ? GameText.Format("hud.nameplate.level", new TextArg("level", key.Level))
            : string.Empty;

        // Within reach of a forge artisan (the village blacksmith too) the forge key opens the forge (ADR-024); what E does
        // is the interact prompt's to say (InteractionController). ADR-108 D4: a chosen title takes the realm line.
        this.Realm = key.NearForge ? GameText.Format("hud.nameplate.forge")
            : key.Kind == EntityKind.Player && key.ShowRealm
            ? GameText.Format("hud.nameplate.realm_badge", new TextArg("realm", key.TitleId.Length > 0
                ? GameText.Get("title." + key.TitleId)
                : GameText.PowerRealmName(key.RealmCode)))
            : string.Empty;
    }
}
