using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Inspector of <see cref="UiWindow"/> drawn by MyInspector, with a live preview of the layout
/// (generated objects are never saved).
/// </summary>
[CustomEditor(typeof(UiWindow))]
public class UiWindowEditor : MyInspector.Editor.MyInspector
{
    private const string LivePreviewKey = "UiBuilder.LivePreview";

    private static readonly GUIContent LivePreviewContent = new ("Live Preview", "Rebuild the preview on each change");

    private static bool _rebuildScheduled;
    private static UiWindow _scheduledWindow;

    private static bool LivePreview
    {
        get => EditorPrefs.GetBool(LivePreviewKey, true);
        set => EditorPrefs.SetBool(LivePreviewKey, value);
    }

    [InitializeOnLoadMethod]
    private static void RegisterPrefabStageCallback()
    {
        PrefabStage.prefabStageOpened += OnPrefabStageOpened;
    }

    private static void OnPrefabStageOpened(PrefabStage stage)
    {
        var window = stage.prefabContentsRoot.GetComponentInChildren<UiWindow>(true);

        if (window)
        {
            ConfigureEnvironmentCanvas(stage);
        }

        if (window && LivePreview)
        {
            ScheduleRebuild(window);
        }
    }

    /// <summary>
    /// The canvas created by Unity around a UI prefab opened in isolation uses default settings
    /// (100 pixels per unit, no scaler): sliced sprites get huge borders. Applies the game canvas settings instead.
    /// </summary>
    private static void ConfigureEnvironmentCanvas(PrefabStage stage)
    {
        var parent = stage.prefabContentsRoot.transform.parent;
        var canvas = parent ? parent.GetComponentInParent<Canvas>(true) : null;
        var data = InterfaceData.Asset;

        if (!canvas || !data)
        {
            return;
        }

        var scaler = canvas.GetComponent<CanvasScaler>();

        if (!scaler)
        {
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = data.ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = data.MatchWidthOrHeight;
        scaler.referencePixelsPerUnit = data.ReferencePixelsPerUnit;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Undo.undoRedoPerformed += OnUndoRedo;

        var window = (UiWindow) target;

        // Windows created before the CanvasRenderer requirement: without it the prefab opens without canvas
        if (window && CanPreview(window) && !window.GetComponent<CanvasRenderer>())
        {
            Undo.AddComponent<CanvasRenderer>(window.gameObject);
        }

        if (window && LivePreview && CanPreview(window) && !window.HasGeneratedFrame())
        {
            ScheduleRebuild(window);
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    public override void OnInspectorGUI()
    {
        EditorGUI.BeginChangeCheck();
        base.OnInspectorGUI();

        var changed = EditorGUI.EndChangeCheck();
        var window = (UiWindow) target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

        if (Application.isPlaying)
        {
            if (GUILayout.Button("Rebuild"))
            {
                window.Build();
            }

            return;
        }

        if (!CanPreview(window))
        {
            EditorGUILayout.HelpBox("Open the prefab to preview the window.", MessageType.Info);

            if (GUILayout.Button("Open Prefab"))
            {
                AssetDatabase.OpenAsset(window.gameObject);
            }

            return;
        }

        if (!InterfaceData.Asset)
        {
            EditorGUILayout.HelpBox($"No InterfaceData found at Resources/{InterfaceData.ResourcesPath}.", MessageType.Error);

            if (GUILayout.Button("Generate Default Prefabs"))
            {
                UiBuilderPrefabGenerator.Generate();
            }

            return;
        }

        LivePreview = EditorGUILayout.Toggle(LivePreviewContent, LivePreview);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Rebuild"))
            {
                Rebuild(window);
            }

            if (GUILayout.Button("Clear"))
            {
                window.Clear();
            }
        }

        if (changed && LivePreview)
        {
            ScheduleRebuild(window);
        }
    }

    private void OnUndoRedo()
    {
        var window = (UiWindow) target;

        if (window && LivePreview && CanPreview(window))
        {
            ScheduleRebuild(window);
        }
    }

    /// <summary>
    /// The preview is only built in a prefab stage or a scene, never directly in a prefab asset.
    /// </summary>
    private static bool CanPreview(UiWindow window)
    {
        return !PrefabUtility.IsPartOfPrefabAsset(window);
    }

    private static void ScheduleRebuild(UiWindow window)
    {
        _scheduledWindow = window;

        if (_rebuildScheduled)
        {
            return;
        }

        _rebuildScheduled = true;
        EditorApplication.delayCall += RunScheduledRebuild;
    }

    private static void RunScheduledRebuild()
    {
        var window = _scheduledWindow;

        _rebuildScheduled = false;
        _scheduledWindow = null;

        if (window && !Application.isPlaying)
        {
            Rebuild(window);
        }
    }

    private static void Rebuild(UiWindow window)
    {
        // Generated objects are never saved: the prefab only needs to be dirty for layout changes,
        // which the serialized object already handles
        window.Build();
        SceneView.RepaintAll();
    }
}
