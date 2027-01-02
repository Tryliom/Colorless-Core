using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fades and slides a set of UI elements in or out together, e.g. the elements of a page of a menu.
/// Hiding moves each element toward its side (<see cref="UiTransitionDirection"/>) while fading it out, then deactivates it;
/// showing activates the elements and brings them back to their position while fading them in.
/// A transition can be reversed while it plays. The targets are set in the Inspector or by code (<see cref="Add"/>).
/// Elements placed by a layout group: their position is read after a rebuild of the layout, which places them again at the end.
/// </summary>
public class UiTransitionGroup : MonoBehaviour
{
    [Serializable]
    private class Entry
    {
        public RectTransform Target;
        public UiTransitionDirection Direction = UiTransitionDirection.NearestVerticalEdge;

        [NonSerialized] public CanvasGroup CanvasGroup;
        [NonSerialized] public RectTransform RootCanvas;
        // Parent with a layout group placing the element, null when none
        [NonSerialized] public RectTransform Layout;
        [NonSerialized] public Vector2 RestPosition;
        [NonSerialized] public Vector2 Offset;
        // Last position given by the transition, to detect the moves of the layout
        [NonSerialized] public Vector2 WrittenPosition;
        [NonSerialized] public bool HasWritten;
    }

    // Longest time step of a frame (30 fps)
    private const float MaxStep = 1f / 30f;

    private static readonly Vector3[] Corners = new Vector3[4];

    [SerializeField] private List<Entry> _entries = new ();
    [Tooltip("When false, the targets are hidden (deactivated) at Awake")]
    [SerializeField] private bool _startVisible = true;
    [Min(0.01f)] [SerializeField] private float _showDuration = 0.22f;
    [Min(0.01f)] [SerializeField] private float _hideDuration = 0.15f;
    [Tooltip("Length of the slide, in units of the root canvas")]
    [SerializeField] private float _distance = 120f;
    [Tooltip("Fades the elements while they slide. Without fade, they slide from/to outside the canvas: for elements over a background " +
             "drawing things under them (each element fades on its own, what is under it shows through while transparent)")]
    [SerializeField] private bool _fade = true;
    [Tooltip("The elements receive no pointer event (click, hover) until they are fully shown, " +
             "e.g. to avoid tooltips of elements passing under the cursor")]
    [SerializeField] private bool _blockInputWhileShowing;

    // 0: hidden, 1: shown
    private float _visibility = 1f;
    private float _goal = 1f;
    private bool _playing;
    private Action _onComplete;
    private Canvas.WillRenderCanvases _reapplyAfterLayout;
    private bool _layoutHooked;

    /// <summary>
    /// True when the group is shown or being shown.
    /// </summary>
    public bool IsVisible => _goal > 0.5f;

    public bool IsPlaying => _playing;

    private void Awake()
    {
        // The entries added by code before the activation of the group are already prepared
        foreach (var entry in _entries)
        {
            if (!entry.CanvasGroup)
            {
                Prepare(entry);
            }
        }

        if (!_startVisible)
        {
            SetVisibleInstant(false);
        }
    }

    /// <summary>
    /// Overrides the timings of the group (for groups created by code).
    /// </summary>
    public UiTransitionGroup Configure(float showDuration, float hideDuration, float distance)
    {
        _showDuration = Mathf.Max(0.01f, showDuration);
        _hideDuration = Mathf.Max(0.01f, hideDuration);
        _distance = distance;

        return this;
    }

    /// <summary>
    /// Changes the direction of every element, used by the next transition starting from a shown or hidden state.
    /// </summary>
    public UiTransitionGroup SetDirection(UiTransitionDirection direction)
    {
        foreach (var entry in _entries)
        {
            entry.Direction = direction;
        }

        return this;
    }

    /// <summary>
    /// With <paramref name="block"/>, the elements receive no pointer event (click, hover) until they are fully shown.
    /// </summary>
    public UiTransitionGroup SetBlockInputWhileShowing(bool block)
    {
        _blockInputWhileShowing = block;

        return this;
    }

    /// <summary>
    /// With <paramref name="fade"/> false, the elements are not faded: they slide from/to outside the canvas instead.
    /// </summary>
    public UiTransitionGroup SetFade(bool fade)
    {
        _fade = fade;

        return this;
    }

    /// <summary>
    /// Adds an element to the group. Its current position is its rest position: add it while the group is not playing.
    /// </summary>
    public UiTransitionGroup Add(RectTransform target, UiTransitionDirection direction = UiTransitionDirection.NearestVerticalEdge)
    {
        if (!target)
        {
            return this;
        }

        foreach (var existing in _entries)
        {
            if (existing.Target == target)
            {
                return this;
            }
        }

        var entry = new Entry { Target = target, Direction = direction };

        Prepare(entry);
        _entries.Add(entry);

        return this;
    }

    /// <summary>
    /// Element to use first when the group is opened, the highest one with something to click if null or hidden.
    /// </summary>
    public RectTransform FirstFocus { get; set; }

    /// <summary>
    /// The first element to use of the group is now the one to use (see <see cref="UiFocus"/> and <see cref="FirstFocus"/>).
    /// </summary>
    public void RequestFocus()
    {
        if (FirstFocus && FirstFocus.gameObject.activeInHierarchy)
        {
            UiFocus.Request(FirstFocus);

            return;
        }

        RectTransform highest = null;
        var highestPosition = float.MinValue;

        foreach (var entry in _entries)
        {
            if (!entry.Target)
            {
                continue;
            }

            foreach (var selectable in entry.Target.GetComponentsInChildren<UnityEngine.UI.Selectable>())
            {
                if (!selectable.IsInteractable() || selectable is UnityEngine.UI.Scrollbar)
                {
                    continue;
                }

                // At its place, without the slide of the transition
                var slide = entry.Target.anchoredPosition - entry.RestPosition;
                var parent = entry.Target.parent;
                var position = selectable.transform.position.y - (parent ? parent.TransformVector(slide).y : slide.y);

                if (position > highestPosition)
                {
                    highest = entry.Target;
                    highestPosition = position;
                }

                break;
            }
        }

        UiFocus.Request(highest);
    }

    /// <summary>
    /// Removes all the elements, put back at their rest position and fully visible.
    /// </summary>
    public void Clear()
    {
        foreach (var entry in _entries)
        {
            ResetEntry(entry);
        }

        _entries.Clear();
        _playing = false;
        SetLayoutHook(false);
        _onComplete = null;
    }

    /// <summary>
    /// Activates the elements and plays the transition in. <paramref name="onShown"/> is called at the end,
    /// unless another transition is requested before.
    /// </summary>
    public void Show(Action onShown = null)
    {
        _onComplete = onShown;

        // Deactivated by another script: shown from the hidden state
        if (!_playing && !IsAnyTargetActive())
        {
            _visibility = 0f;
        }

        if (!_playing && _visibility >= 1f)
        {
            SetTargetsActive(true);
            Finish();

            return;
        }

        // From the hidden state: the elements start away from their position
        if (!_playing)
        {
            foreach (var entry in _entries)
            {
                if (!entry.Target)
                {
                    continue;
                }

                entry.Target.gameObject.SetActive(true);

                // Placed by a layout: its position is the one given by the layout now that it is active
                if (entry.Layout)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(entry.Layout);
                    entry.RestPosition = entry.Target.anchoredPosition;
                }
                else
                {
                    entry.Target.anchoredPosition = entry.RestPosition;
                }

                entry.HasWritten = false;
                entry.Offset = ComputeOffset(entry);
            }

            Apply(_visibility);
        }

        _goal = 1f;
        _playing = true;
        SetLayoutHook(true);
        SetInteractable(true);

        // Only the pointer events are blocked, made back at the end (see Finish): not interactable, the buttons would look disabled
        if (_blockInputWhileShowing)
        {
            SetBlocksRaycasts(false);
        }
    }

    /// <summary>
    /// Plays the transition in from the hidden state, even when the elements are already shown (e.g. their content was just replaced).
    /// </summary>
    public void ShowFromHidden(Action onShown = null)
    {
        _playing = false;
        _visibility = 0f;
        Show(onShown);
    }

    /// <summary>
    /// Plays the transition out, then deactivates the elements. <paramref name="onHidden"/> is called at the end,
    /// unless another transition is requested before.
    /// </summary>
    public void Hide(Action onHidden = null)
    {
        _onComplete = onHidden;

        // Already hidden, or deactivated by another script: nothing to play
        if (!_playing && _visibility <= 0f || !IsAnyTargetActive())
        {
            _visibility = 0f;
            _goal = 0f;
            _playing = false;
            Finish();

            return;
        }

        // From the shown state: the rest positions are taken again, the layout may have changed
        if (!_playing)
        {
            foreach (var entry in _entries)
            {
                if (!entry.Target)
                {
                    continue;
                }

                entry.RestPosition = entry.Target.anchoredPosition;
                entry.HasWritten = false;
                entry.Offset = ComputeOffset(entry);
            }
        }

        _goal = 0f;
        _playing = true;
        SetLayoutHook(true);
        // No click while leaving, without the disabled look of the buttons
        SetBlocksRaycasts(false);
    }

    /// <summary>
    /// Shows or hides the elements right away, the pending callback is dropped.
    /// </summary>
    public void SetVisibleInstant(bool visible)
    {
        _onComplete = null;
        _playing = false;
        SetLayoutHook(false);
        _visibility = visible ? 1f : 0f;
        _goal = _visibility;

        foreach (var entry in _entries)
        {
            if (!entry.Target)
            {
                continue;
            }

            ResetEntry(entry);
            entry.Target.gameObject.SetActive(visible);
        }
    }

    private void OnDisable()
    {
        SetLayoutHook(false);
    }

    /// <summary>
    /// While playing, the positions are applied again after the layouts are rebuilt (before rendering),
    /// otherwise a layout rebuilt during the transition puts its elements back at their place for a frame.
    /// </summary>
    private void SetLayoutHook(bool active)
    {
        if (active == _layoutHooked)
        {
            return;
        }

        if (active)
        {
            var hasLayout = false;

            foreach (var entry in _entries)
            {
                if (entry.Layout)
                {
                    hasLayout = true;
                }
            }

            if (!hasLayout)
            {
                return;
            }
        }

        _reapplyAfterLayout ??= ReapplyAfterLayout;
        _layoutHooked = active;

        if (active)
        {
            Canvas.willRenderCanvases += _reapplyAfterLayout;
        }
        else
        {
            Canvas.willRenderCanvases -= _reapplyAfterLayout;
        }
    }

    private void ReapplyAfterLayout()
    {
        if (_playing)
        {
            Apply(_visibility);
        }
    }

    private void Update()
    {
        if (!_playing)
        {
            return;
        }

        var duration = _goal > _visibility ? _showDuration : _hideDuration;

        // Step limited: the frame after a rebuild of the content can be long, the transition would end without being seen
        var step = Mathf.Min(Time.unscaledDeltaTime, MaxStep);

        _visibility = Mathf.MoveTowards(_visibility, _goal, step / duration);
        Apply(_visibility);

        if (_visibility == _goal)
        {
            _playing = false;
            Finish();
        }
    }

    private void Finish()
    {
        SetLayoutHook(false);

        // Hidden: the elements are put back as they were, so that a script activating them shows them normally
        if (_goal <= 0f)
        {
            foreach (var entry in _entries)
            {
                if (!entry.Target)
                {
                    continue;
                }

                ResetEntry(entry);
                entry.Target.gameObject.SetActive(false);
            }
        }
        else
        {
            Apply(1f);
            SetInteractable(true);
        }

        // The layouts place their elements again (their size may have changed during the transition)
        foreach (var entry in _entries)
        {
            if (entry.Layout)
            {
                LayoutRebuilder.MarkLayoutForRebuild(entry.Layout);
            }
        }

        var callback = _onComplete;

        _onComplete = null;
        callback?.Invoke();
    }

    private void Apply(float visibility)
    {
        // Ease out cubic: fast at the start of the show, slow at the start of the hide
        var remaining = 1f - visibility;
        var travel = remaining * remaining * remaining;

        foreach (var entry in _entries)
        {
            if (!entry.Target)
            {
                continue;
            }

            // Placed by a layout: moved by it since the last frame (e.g. its size changed when its content was built),
            // the new place is its rest position, otherwise the element would jump at the end of the transition
            if (entry.Layout && entry.HasWritten && entry.Target.anchoredPosition != entry.WrittenPosition)
            {
                entry.RestPosition = entry.Target.anchoredPosition;
            }

            var position = entry.RestPosition + entry.Offset * travel;

            entry.Target.anchoredPosition = position;
            entry.WrittenPosition = position;
            entry.HasWritten = true;
            entry.CanvasGroup.alpha = _fade ? visibility : 1f;
        }
    }

    private void SetBlocksRaycasts(bool blocksRaycasts)
    {
        foreach (var entry in _entries)
        {
            if (entry.CanvasGroup)
            {
                entry.CanvasGroup.blocksRaycasts = blocksRaycasts;
            }
        }
    }

    private void SetInteractable(bool interactable)
    {
        foreach (var entry in _entries)
        {
            if (!entry.CanvasGroup)
            {
                continue;
            }

            entry.CanvasGroup.interactable = interactable;
            entry.CanvasGroup.blocksRaycasts = interactable;
        }
    }

    private void SetTargetsActive(bool active)
    {
        foreach (var entry in _entries)
        {
            if (entry.Target)
            {
                entry.Target.gameObject.SetActive(active);
            }
        }
    }

    private bool IsAnyTargetActive()
    {
        foreach (var entry in _entries)
        {
            if (entry.Target && entry.Target.gameObject.activeSelf)
            {
                return true;
            }
        }

        return false;
    }

    private static void ResetEntry(Entry entry)
    {
        if (!entry.Target)
        {
            return;
        }

        entry.Target.anchoredPosition = entry.RestPosition;
        entry.HasWritten = false;

        if (entry.CanvasGroup)
        {
            entry.CanvasGroup.alpha = 1f;
            entry.CanvasGroup.interactable = true;
            entry.CanvasGroup.blocksRaycasts = true;
        }
    }

    private static void Prepare(Entry entry)
    {
        if (!entry.Target)
        {
            return;
        }

        if (!entry.Target.TryGetComponent(out entry.CanvasGroup))
        {
            entry.CanvasGroup = entry.Target.gameObject.AddComponent<CanvasGroup>();
        }

        entry.RestPosition = entry.Target.anchoredPosition;
        entry.RootCanvas = FindRootCanvas(entry.Target);
        entry.Layout = FindLayout(entry.Target);
    }

    /// <summary>
    /// Parent whose layout group places <paramref name="target"/>, null when it is placed freely.
    /// </summary>
    private static RectTransform FindLayout(RectTransform target)
    {
        var parent = target.parent as RectTransform;

        if (!parent || !parent.TryGetComponent<LayoutGroup>(out _))
        {
            return null;
        }

        if (target.TryGetComponent<ILayoutIgnorer>(out var ignorer) && ignorer.ignoreLayout)
        {
            return null;
        }

        return parent;
    }

    /// <summary>
    /// Topmost canvas above <paramref name="target"/>, found even when the hierarchy is inactive.
    /// </summary>
    private static RectTransform FindRootCanvas(Transform target)
    {
        RectTransform root = null;

        for (var parent = target.parent; parent; parent = parent.parent)
        {
            if (parent.TryGetComponent<Canvas>(out _))
            {
                root = parent as RectTransform;
            }
        }

        return root;
    }

    /// <summary>
    /// Offset of the element when hidden, in the space of its parent. The element must be at its rest position.
    /// </summary>
    private Vector2 ComputeOffset(Entry entry)
    {
        var direction = ResolveDirection(entry);
        var distance = _fade ? _distance : GetOffscreenDistance(entry, direction);
        var offset = direction switch
        {
            UiTransitionDirection.Up => new Vector2(0f, distance),
            UiTransitionDirection.Down => new Vector2(0f, -distance),
            UiTransitionDirection.Left => new Vector2(-distance, 0f),
            UiTransitionDirection.Right => new Vector2(distance, 0f),
            _ => Vector2.zero,
        };

        var parent = entry.Target.parent;

        if (!entry.RootCanvas || !parent || offset == Vector2.zero)
        {
            return offset;
        }

        // Distance in units of the canvas, converted for scaled parents
        var world = entry.RootCanvas.TransformVector(offset);

        return parent.InverseTransformVector(world);
    }

    /// <summary>
    /// Distance for the element to fully leave the root canvas toward <paramref name="direction"/>, in units of the canvas.
    /// The element must be at its rest position.
    /// </summary>
    private float GetOffscreenDistance(Entry entry, UiTransitionDirection direction)
    {
        if (!entry.RootCanvas)
        {
            return _distance;
        }

        entry.Target.GetWorldCorners(Corners);

        var min = entry.RootCanvas.InverseTransformPoint(Corners[0]);
        var max = entry.RootCanvas.InverseTransformPoint(Corners[2]);
        var rect = entry.RootCanvas.rect;
        // A few units more, for the borders drawn outside of the rect
        const float margin = 20f;

        return direction switch
        {
            UiTransitionDirection.Up => Mathf.Max(0f, rect.yMax - Mathf.Min(min.y, max.y)) + margin,
            UiTransitionDirection.Down => Mathf.Max(0f, Mathf.Max(min.y, max.y) - rect.yMin) + margin,
            UiTransitionDirection.Left => Mathf.Max(0f, Mathf.Max(min.x, max.x) - rect.xMin) + margin,
            UiTransitionDirection.Right => Mathf.Max(0f, rect.xMax - Mathf.Min(min.x, max.x)) + margin,
            _ => 0f,
        };
    }

    private static UiTransitionDirection ResolveDirection(Entry entry)
    {
        var direction = entry.Direction;

        if (direction is not (UiTransitionDirection.NearestVerticalEdge or UiTransitionDirection.NearestHorizontalEdge or UiTransitionDirection.NearestEdge))
        {
            return direction;
        }

        if (!entry.RootCanvas)
        {
            return UiTransitionDirection.None;
        }

        entry.Target.GetWorldCorners(Corners);

        var center = entry.RootCanvas.InverseTransformPoint((Corners[0] + Corners[2]) * 0.5f);
        var rect = entry.RootCanvas.rect;
        var x = Mathf.InverseLerp(rect.xMin, rect.xMax, center.x);
        var y = Mathf.InverseLerp(rect.yMin, rect.yMax, center.y);
        var vertical = y >= 0.5f ? UiTransitionDirection.Up : UiTransitionDirection.Down;
        var horizontal = x >= 0.5f ? UiTransitionDirection.Right : UiTransitionDirection.Left;

        if (direction == UiTransitionDirection.NearestVerticalEdge)
        {
            return vertical;
        }

        if (direction == UiTransitionDirection.NearestHorizontalEdge)
        {
            return horizontal;
        }

        return Mathf.Min(y, 1f - y) <= Mathf.Min(x, 1f - x) ? vertical : horizontal;
    }
}
