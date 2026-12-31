using System;
using System.Collections.Generic;
using MyInspector;
using UnityEngine;

namespace ColorlessOdyssey
{
    public enum ModConfigType
    {
        Toggle,
        Slider,
        Choice,
        Key
    }

    /// <summary>Group of settings of a mod, displayed under its title in the settings window of the mod.</summary>
    [Serializable]
    public class ModConfigSection
    {
        public string Title;
        public List<ModConfigEntry> Entries = new();

        public ModConfigSection()
        {
        }

        public ModConfigSection(string title, params ModConfigEntry[] entries)
        {
            Title = title;
            Entries.AddRange(entries);
        }
    }

    /// <summary>
    /// Setting of a mod, filled in the inspector of its ModdedGameController or created by code with <see cref="CreateToggle"/>,
    /// <see cref="CreateSlider"/>, <see cref="CreateChoice"/> and <see cref="CreateKey"/>. The value chosen by the player is saved
    /// by the game.
    /// </summary>
    [Serializable]
    public class ModConfigEntry
    {
        [Tooltip("Unique in the mod, used to save and read the value. Changing it loses the value chosen by the players")]
        public string Id;
        public string Label;
        [Tooltip("Optional text displayed when hovering the setting")]
        public string Description;
        public ModConfigType Type;

        [ShowIf(nameof(Type), ModConfigType.Toggle)]
        public bool DefaultToggle;

        [ShowIf(nameof(Type), ModConfigType.Slider)]
        public float DefaultNumber;
        [ShowIf(nameof(Type), ModConfigType.Slider)]
        public float Min;
        [ShowIf(nameof(Type), ModConfigType.Slider)]
        public float Max = 1f;
        [ShowIf(nameof(Type), ModConfigType.Slider)]
        public float Step = 0.1f;

        [ShowIf(nameof(Type), ModConfigType.Choice)]
        public List<string> Options = new();
        [ShowIf(nameof(Type), ModConfigType.Choice), Tooltip("Index of the option, 0 for the first one")]
        public int DefaultChoice;

        [ShowIf(nameof(Type), ModConfigType.Key)]
        public KeyCode DefaultKey;

        // Every type of value fits in a number
        [NonSerialized] private float _value;
        [NonSerialized] private bool _hasValue;

        public static ModConfigEntry CreateToggle(string id, string label, bool defaultValue, string description = null)
        {
            return new ModConfigEntry
            {
                Id = id, Label = label, Description = description, Type = ModConfigType.Toggle, DefaultToggle = defaultValue
            };
        }

        public static ModConfigEntry CreateSlider(string id, string label, float defaultValue, float min, float max, float step = 0.1f,
            string description = null)
        {
            return new ModConfigEntry
            {
                Id = id, Label = label, Description = description, Type = ModConfigType.Slider, DefaultNumber = defaultValue, Min = min,
                Max = max, Step = step
            };
        }

        public static ModConfigEntry CreateChoice(string id, string label, int defaultIndex, IEnumerable<string> options,
            string description = null)
        {
            return new ModConfigEntry
            {
                Id = id, Label = label, Description = description, Type = ModConfigType.Choice, DefaultChoice = defaultIndex,
                Options = new List<string>(options)
            };
        }

        public static ModConfigEntry CreateKey(string id, string label, KeyCode defaultKey, string description = null)
        {
            return new ModConfigEntry
            {
                Id = id, Label = label, Description = description, Type = ModConfigType.Key, DefaultKey = defaultKey
            };
        }

        /// <summary>Current value: 0 or 1 for a toggle, index of a choice, number of the <see cref="KeyCode"/> of a key.</summary>
        public float Value
        {
            get => _hasValue ? _value : DefaultValue;
            set
            {
                _value = Clamp(value);
                _hasValue = true;
            }
        }

        public float DefaultValue => Clamp(Type switch
        {
            ModConfigType.Toggle => DefaultToggle ? 1f : 0f,
            ModConfigType.Slider => DefaultNumber,
            ModConfigType.Choice => DefaultChoice,
            _ => (int) DefaultKey
        });

        public bool IsOn => Value > 0.5f;
        public int ChoiceIndex => Mathf.RoundToInt(Value);
        public KeyCode Key => (KeyCode) Mathf.RoundToInt(Value);

        public void ResetValue()
        {
            _hasValue = false;
        }

        // The saved value may come from another version of the mod, or from a file edited by hand
        private float Clamp(float value)
        {
            if (float.IsNaN(value))
            {
                return 0f;
            }

            return Type switch
            {
                ModConfigType.Toggle => value > 0.5f ? 1f : 0f,
                ModConfigType.Slider => Mathf.Clamp(value, Mathf.Min(Min, Max), Mathf.Max(Min, Max)),
                ModConfigType.Choice => Mathf.Clamp(Mathf.RoundToInt(value), 0, Mathf.Max(0, (Options?.Count ?? 0) - 1)),
                _ => Mathf.Max(0, Mathf.RoundToInt(value))
            };
        }
    }
}
