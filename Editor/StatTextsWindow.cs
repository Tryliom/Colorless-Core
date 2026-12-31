using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ColorlessOdyssey.Editor
{
	/// <summary>
	/// Names of the stats and icons of the game that the descriptions of a mod can use between braces, ex: {FIRE_DAMAGE}.
	/// They come with the mod SDK, "Sync Mod Stubs" updates them. The stats declared by the mods of the project are listed first.
	/// </summary>
	public class StatTextsWindow : EditorWindow
	{
		private const float KeyWidth = 260f;
		private const float CopyWidth = 50f;

		private readonly List<ModLocalizationFile.Table> _tables = new ();
		private string[] _languages = Array.Empty<string>();
		private int _languageIndex;
		private string _search = string.Empty;
		private Vector2 _scroll;

		[MenuItem("Tools/Colorless Core/Stat Texts", priority = 2)]
		public static void Open()
		{
			GetWindow<StatTextsWindow>("Stat Texts").Show();
		}

		private void OnEnable()
		{
			Load();
		}

		private void Load()
		{
			_tables.Clear();
			_languages = Array.Empty<string>();

			var asset = Resources.Load<TextAsset>(ModLocalization.PreviewResource);

			if (!asset)
			{
				return;
			}

			var file = JsonUtility.FromJson<ModLocalizationFile>(asset.text);

			foreach (var table in file.Tables)
			{
				if (table.Name == ModLocalization.StatsTable)
				{
					table.Entries.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
					_tables.Add(table);
				}
			}

			AddModStats();
			_languages = new string[_tables.Count];

			for (var i = 0; i < _tables.Count; i++)
			{
				_languages[i] = _tables[i].Language;

				if (_tables[i].Language == "en")
				{
					_languageIndex = i;
				}
			}
		}

		private void AddModStats()
		{
			foreach (var text in ModLocalization.GetStatTexts())
			{
				if (!ModLocalization.IsModKey(text.Key))
				{
					continue;
				}

				foreach (var table in _tables)
				{
					table.Entries.Insert(0, new ModLocalizationFile.Entry { Key = text.Key, Text = table.Language == "fr" ? text.French : text.English });
				}
			}
		}

		private void OnGUI()
		{
			using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
			{
				_search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
				_languageIndex = EditorGUILayout.Popup(_languageIndex, _languages, EditorStyles.toolbarPopup, GUILayout.Width(60f));

				if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60f)))
				{
					Load();
				}
			}

			if (_tables.Count == 0)
			{
				EditorGUILayout.HelpBox("The texts of the game are missing: this window works in a mod project, once its stubs are synced " +
				                        "(Tools > Colorless Core > Mod Tools).", MessageType.Info);

				return;
			}

			_languageIndex = Mathf.Clamp(_languageIndex, 0, _tables.Count - 1);
			_scroll = EditorGUILayout.BeginScrollView(_scroll);

			foreach (var entry in _tables[_languageIndex].Entries)
			{
				if (!Matches(entry))
				{
					continue;
				}

				using (new EditorGUILayout.HorizontalScope())
				{
					EditorGUILayout.SelectableLabel(entry.Key, GUILayout.Width(KeyWidth), GUILayout.Height(EditorGUIUtility.singleLineHeight));
					EditorGUILayout.LabelField(entry.Text);

					if (GUILayout.Button("Copy", GUILayout.Width(CopyWidth)))
					{
						EditorGUIUtility.systemCopyBuffer = "{" + entry.Key + "}";
					}
				}
			}

			EditorGUILayout.EndScrollView();
		}

		private bool Matches(ModLocalizationFile.Entry entry)
		{
			return string.IsNullOrEmpty(_search) || entry.Key.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
			       || entry.Text.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
		}
	}
}
