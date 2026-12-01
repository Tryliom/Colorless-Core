using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace ColorlessOdyssey
{
	/// <summary>Mod menu: updates the Colorless packages (optionally on a given branch) and syncs the mod stubs.</summary>
	public class ModToolsWindow : EditorWindow
	{
		private const string BranchPrefKey = "ModToolsWindow.Branch.";

		private const string BranchPackageName = "com.tryliom.colorless-core";
		private const string BranchPlaceholder = "0.7.0";
		private const string BranchListPrefKey = "ModToolsWindow.BranchList.";
		private const float BranchButtonWidth = 60f;

		private static readonly string[] PackageNames = { "com.tryliom.colorless-core", "com.tryliom.my-inspector" };

		private readonly string[] _branches = new string[PackageNames.Length];
		private readonly bool[] _loaded = new bool[PackageNames.Length];

		private AddRequest _request;
		private string _requestPackage;

		private string[] _remoteBranches;
		private Process _fetch;
		private Task<string> _fetchOutput;
		private Task<string> _fetchError;

		[MenuItem("Tools/Colorless Core/Mod Tools", priority = 0)]
		public static void Open()
		{
			GetWindow<ModToolsWindow>("Mod Tools");
		}

		// The domain reload triggered by a package update serializes the request but drops the update callback
		private void OnEnable()
		{
			EditorApplication.update -= PollRequest;

			_remoteBranches = EditorPrefs.GetString(BranchListPrefKey + BranchPackageName, string.Empty)
				.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

			if (_request != null)
			{
				EditorApplication.update += PollRequest;
			}
		}

		private void OnDisable()
		{
			EditorApplication.update -= PollRequest;
			StopFetch();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Packages", EditorStyles.boldLabel);

			for (var i = 0; i < PackageNames.Length; i++)
			{
				DrawPackage(i);
			}

			EditorGUILayout.Space();
			EditorGUILayout.LabelField("Mod stubs", EditorStyles.boldLabel);

			using (new EditorGUI.DisabledScope(_request != null))
			{
				if (GUILayout.Button("Sync Mod Stubs"))
				{
					ModStubsSync.SyncNow();
				}
			}
		}

		private void DrawPackage(int index)
		{
			var packageName = PackageNames[index];
			var manifestValue = ReadManifestValue(packageName);
			var isGit = manifestValue != null && manifestValue.Contains(".git");

			if (!_loaded[index])
			{
				_loaded[index] = true;
				_branches[index] = EditorPrefs.GetString(BranchPrefKey + packageName, GetBranch(manifestValue));
			}

			EditorGUILayout.BeginVertical(EditorStyles.helpBox);
			EditorGUILayout.LabelField(packageName, EditorStyles.boldLabel);

			if (!isGit)
			{
				EditorGUILayout.HelpBox("Not referenced by a git URL in manifest.json (embedded or transitive), nothing to update.", MessageType.Info);
				EditorGUILayout.EndVertical();

				return;
			}

			if (packageName == BranchPackageName)
			{
				DrawBranch(index, manifestValue);
			}
			else
			{
				_branches[index] = string.Empty;
			}

			using (new EditorGUI.DisabledScope(_request != null))
			{
				if (GUILayout.Button(_requestPackage == packageName ? "Updating..." : "Update"))
				{
					UpdatePackage(packageName, manifestValue, _branches[index]);
				}
			}

			EditorGUILayout.EndVertical();
		}

		private void DrawBranch(int index, string manifestValue)
		{
			var controlName = "ModToolsBranch";

			EditorGUILayout.BeginHorizontal();

			var rect = EditorGUILayout.GetControlRect();

			EditorGUI.BeginChangeCheck();
			GUI.SetNextControlName(controlName);
			_branches[index] = EditorGUI.TextField(rect, new GUIContent("Branch", "Empty = the repository's default branch."), _branches[index]);

			if (EditorGUI.EndChangeCheck())
			{
				EditorPrefs.SetString(BranchPrefKey + PackageNames[index], _branches[index]);
			}

			if (string.IsNullOrEmpty(_branches[index]) && GUI.GetNameOfFocusedControl() != controlName)
			{
				var placeholderRect = new Rect(rect.x + EditorGUIUtility.labelWidth + 2, rect.y, rect.width - EditorGUIUtility.labelWidth - 2, rect.height);
				var color = GUI.color;

				GUI.color = new Color(1f, 1f, 1f, 0.4f);
				GUI.Label(placeholderRect, BranchPlaceholder, EditorStyles.label);
				GUI.color = color;
			}

			using (new EditorGUI.DisabledScope(_remoteBranches.Length == 0))
			{
				if (GUILayout.Button("Select", EditorStyles.popup, GUILayout.Width(BranchButtonWidth)))
				{
					ShowBranchMenu(index);
				}
			}

			using (new EditorGUI.DisabledScope(_fetch != null))
			{
				var label = new GUIContent(_fetch != null ? "..." : "Fetch", "Gets the branches of the repository.");

				if (GUILayout.Button(label, GUILayout.Width(BranchButtonWidth)))
				{
					FetchBranches(manifestValue);
				}
			}

			EditorGUILayout.EndHorizontal();
		}

		private void ShowBranchMenu(int index)
		{
			var menu = new GenericMenu();

			menu.AddItem(new GUIContent("Default branch"), string.IsNullOrEmpty(_branches[index]), () => SelectBranch(index, string.Empty));
			menu.AddSeparator(string.Empty);

			foreach (var branch in _remoteBranches)
			{
				var name = branch;

				// A '/' in the name creates a sub menu
				menu.AddItem(new GUIContent(name), _branches[index] == name, () => SelectBranch(index, name));
			}

			menu.ShowAsContext();
		}

		private void SelectBranch(int index, string branch)
		{
			// A focused text field would keep displaying its previous text
			GUI.FocusControl(null);

			_branches[index] = branch;
			EditorPrefs.SetString(BranchPrefKey + PackageNames[index], branch);
			Repaint();
		}

		/// <summary>Runs "git ls-remote" in the background, the result is read by <see cref="PollFetch"/>.</summary>
		private void FetchBranches(string manifestValue)
		{
			// Git does not know the UPM syntax: "git+" prefix, "?path=" query and "#revision" fragment
			var url = StripFragment(manifestValue);
			var query = url.IndexOf('?');

			if (query >= 0)
			{
				url = url[..query];
			}

			if (url.StartsWith("git+", StringComparison.Ordinal))
			{
				url = url["git+".Length..];
			}

			var startInfo = new ProcessStartInfo("git", $"ls-remote --heads \"{url}\"")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			};

			// Fails instead of waiting for credentials in a hidden terminal
			startInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";

			try
			{
				_fetch = Process.Start(startInfo);
			}
			catch (Exception exception)
			{
				Debug.LogError($"[ModTools] Could not start git. Is it installed and in PATH?\n{exception.Message}");

				return;
			}

			_fetchOutput = _fetch!.StandardOutput.ReadToEndAsync();
			_fetchError = _fetch.StandardError.ReadToEndAsync();
			EditorApplication.update += PollFetch;
		}

		private void PollFetch()
		{
			if (!_fetch.HasExited || !_fetchOutput.IsCompleted || !_fetchError.IsCompleted)
			{
				return;
			}

			if (_fetch.ExitCode != 0)
			{
				Debug.LogError($"[ModTools] Could not get the branches: {_fetchError.Result}");
			}
			else
			{
				_remoteBranches = ParseBranches(_fetchOutput.Result);
				EditorPrefs.SetString(BranchListPrefKey + BranchPackageName, string.Join("\n", _remoteBranches));
			}

			StopFetch();
			Repaint();
		}

		private void StopFetch()
		{
			EditorApplication.update -= PollFetch;

			if (_fetch == null)
			{
				return;
			}

			if (!_fetch.HasExited)
			{
				_fetch.Kill();
			}

			_fetch.Dispose();
			_fetch = null;
		}

		/// <summary>Reads the lines formatted as "hash	refs/heads/name".</summary>
		private static string[] ParseBranches(string output)
		{
			var branches = new List<string>();

			foreach (Match match in Regex.Matches(output, "refs/heads/(\\S+)"))
			{
				branches.Add(match.Groups[1].Value);
			}

			branches.Sort(StringComparer.OrdinalIgnoreCase);

			return branches.ToArray();
		}

		private void UpdatePackage(string packageName, string manifestValue, string branch)
		{
			var url = StripFragment(manifestValue);
			var target = string.IsNullOrWhiteSpace(branch) ? url : $"{url}#{branch.Trim()}";
			
			_requestPackage = packageName;
			_request = Client.Add(target);
			EditorApplication.update += PollRequest;
		}

		private void PollRequest()
		{
			if (_request == null || !_request.IsCompleted)
			{
				return;
			}

			EditorApplication.update -= PollRequest;

			// After a domain reload the restored request can report Failure without an Error even though the update succeeded
			if (_request.Status == StatusCode.Failure && _request.Error != null)
			{
				Debug.LogError($"[ModTools] Update of {_requestPackage} failed: {_request.Error.message}");
			}

			_request = null;
			_requestPackage = null;
			Repaint();
		}

		private static string ReadManifestValue(string packageName)
		{
			var manifestPath = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Packages", "manifest.json");

			if (!File.Exists(manifestPath))
			{
				return null;
			}

			var match = Regex.Match(File.ReadAllText(manifestPath), "\"" + Regex.Escape(packageName) + "\"\\s*:\\s*\"([^\"]+)\"");

			return match.Success ? match.Groups[1].Value : null;
		}

		private static string StripFragment(string value)
		{
			var hash = value.IndexOf('#');

			return hash >= 0 ? value[..hash] : value;
		}

		/// <summary>Returns the branch/tag in the git URL fragment, or empty when there is none or it is a commit hash.</summary>
		private static string GetBranch(string value)
		{
			var hash = value?.IndexOf('#') ?? -1;

			if (hash < 0)
			{
				return string.Empty;
			}

			var fragment = value[(hash + 1)..];

			return Regex.IsMatch(fragment, "^[0-9a-f]{40}$") ? string.Empty : fragment;
		}
	}
}
