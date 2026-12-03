using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

#if UNITY_EDITOR
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;
#endif

/// <summary>
/// Text displayed by the UI builder: a <see cref="LocalizedString"/> (table + entry) or a plain string.
/// Implicitly convertible from <see cref="string"/> and <see cref="LocalizedString"/>.
/// </summary>
[Serializable]
public class UiText
{
    [Tooltip("Use a localized string (table + entry) instead of a plain text")]
    public bool UseLocalization = true;
    public LocalizedString Localized = new ();
    public string Plain;

    public bool IsEmpty => UseLocalization ? Localized == null || Localized.IsEmpty : string.IsNullOrEmpty(Plain);

    public UiText() {}

    public UiText(string plain)
    {
        UseLocalization = false;
        Plain = plain;
    }

    public UiText(LocalizedString localized)
    {
        UseLocalization = true;
        Localized = localized;
    }

    /// <summary>
    /// Creates a localized text from a table collection name and an entry key.
    /// </summary>
    public static UiText Localize(string table, string key)
    {
        return new UiText(new LocalizedString(table, key));
    }

    public static implicit operator UiText(string plain) => new (plain);
    public static implicit operator UiText(LocalizedString localized) => new (localized);

    /// <summary>
    /// Resolves the text synchronously. In edit mode, the project locale value is read from the editor tables.
    /// </summary>
    public string Resolve()
    {
        if (!UseLocalization)
        {
            return Plain ?? string.Empty;
        }

        if (Localized == null || Localized.IsEmpty)
        {
            return string.Empty;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            return ResolveInEditor(Localized);
        }
#endif

        return Localized.GetLocalizedString();
    }

#if UNITY_EDITOR
    private static string ResolveInEditor(LocalizedString localized)
    {
        try
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(localized.TableReference);

            if (!collection)
            {
                return localized.TableEntryReference.ToString();
            }

            var sharedEntry = collection.SharedData.GetEntryFromReference(localized.TableEntryReference);

            if (sharedEntry == null)
            {
                return localized.TableEntryReference.ToString();
            }

            var locale = LocalizationSettings.ProjectLocale;
            var table = locale ? collection.GetTable(locale.Identifier) as StringTable : null;
            var entry = table ? table.GetEntry(sharedEntry.Id) : null;

            return entry != null && !string.IsNullOrEmpty(entry.LocalizedValue) ? entry.LocalizedValue : sharedEntry.Key;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[UiText] Could not resolve localized string in editor: {exception.Message}");

            return localized.TableEntryReference.ToString();
        }
    }
#endif
}
