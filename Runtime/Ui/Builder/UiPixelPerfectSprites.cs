using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Displays the pixel art sprites of a text (e.g. key icons) at least at their size in the sprite sheet, in screen
/// pixels: below it, some lines of the icons are lost (e.g. an outline). Bigger sprites keep the size of the text.
/// In an auto sized text, the sprites are not enlarged beyond the height of the text, and keep the size of the text when
/// enlarging them would shrink the letters too much.
/// Only the sprites of the assets registered with <see cref="RegisterPixelArt"/> are resized, with a size tag added
/// around them when the text is parsed (the text itself is unchanged), the rest of the text keeps its size.
/// Added automatically at the end of the frame to any text displaying a registered sprite (whatever sets its text:
/// UI builder, localization component, script), or right away with <see cref="Ensure"/> before measuring a text.
/// <see cref="Exclude"/> keeps a text at its own size.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class UiPixelPerfectSprites : MonoBehaviour, ITextPreprocessor
{
    private const string SpriteTag = "<sprite";
    // Auto sized text: the sprites are not enlarged when the letters would get smaller than this ratio of their size
    private const float MinLetterSizeRatio = 0.75f;

    private static readonly HashSet<string> PixelArtAssets = new(StringComparer.OrdinalIgnoreCase);
    private static readonly StringBuilder Builder = new();
    // Texts displaying a registered sprite, the component is added to them at the end of the frame (not during the
    // canvas rebuild sending the text changes)
    private static readonly List<TMP_Text> PendingTexts = new();
    private static bool _isHooked;

    private TMP_Text _text;
    // Font size given to the pixel art sprites, 0 = not measured yet (sprites at the size of the text)
    private float _spriteSize;
    // Vertical offset (em of the text) keeping an enlarged sprite centered on the letters, 0 = none
    private float _spriteOffset;
    private string _measuredText;
    private float _measuredFontSize;
    private Vector2Int _measuredScreenSize;
    private Vector3 _measuredScale;
    private Vector2 _measuredRectSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PendingTexts.Clear();
        _isHooked = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (_isHooked)
        {
            return;
        }

        _isHooked = true;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnAnyTextChanged);
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnAnyTextChanged);

        var runner = new GameObject(nameof(UiPixelPerfectSprites)) { hideFlags = HideFlags.HideAndDontSave };

        DontDestroyOnLoad(runner);
        runner.AddComponent<PendingTextsRunner>();
    }

    /// <summary>
    /// Called by TMP each time a text is generated: the texts displaying a registered sprite are kept for the end of the frame.
    /// </summary>
    private static void OnAnyTextChanged(UnityEngine.Object changed)
    {
        if (PixelArtAssets.Count == 0 || changed is not TMP_Text text || text.TryGetComponent<UiPixelPerfectSprites>(out _))
        {
            return;
        }

        if (HasPixelArtSprite(text) && !PendingTexts.Contains(text))
        {
            PendingTexts.Add(text);
        }
    }

    private static bool HasPixelArtSprite(TMP_Text text)
    {
        var value = text.text;
        var start = string.IsNullOrEmpty(value) ? -1 : value.IndexOf(SpriteTag, StringComparison.Ordinal);

        if (start < 0)
        {
            return false;
        }

        var isDefaultPixelArt = IsDefaultPixelArt(text);

        while (start >= 0)
        {
            var end = value.IndexOf('>', start);

            if (end < 0)
            {
                return false;
            }

            if (IsPixelArtTag(value, start, end, isDefaultPixelArt))
            {
                return true;
            }

            start = value.IndexOf(SpriteTag, end + 1, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsDefaultPixelArt(TMP_Text text)
    {
        var defaultAsset = text.spriteAsset ? text.spriteAsset : TMP_Settings.defaultSpriteAsset;

        return defaultAsset && PixelArtAssets.Contains(defaultAsset.name);
    }

    /// <summary>
    /// Adds the component to the texts kept during the frame.
    /// </summary>
    private sealed class PendingTextsRunner : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (PendingTexts.Count == 0)
            {
                return;
            }

            foreach (var text in PendingTexts)
            {
                if (text && !text.TryGetComponent<UiPixelPerfectSprites>(out _))
                {
                    text.gameObject.AddComponent<UiPixelPerfectSprites>();
                }
            }

            PendingTexts.Clear();
        }
    }

    /// <summary>
    /// Keeps the sprites of <paramref name="text"/> at their own size (e.g. a small key above a character).
    /// </summary>
    public static void Exclude(TMP_Text text)
    {
        if (!Application.isPlaying || !text)
        {
            return;
        }

        if (!text.TryGetComponent<UiPixelPerfectSprites>(out var component))
        {
            component = text.gameObject.AddComponent<UiPixelPerfectSprites>();
        }

        component.enabled = false;
    }

    /// <summary>
    /// Sprites of <paramref name="spriteAsset"/> are displayed at least at their native size in the texts.
    /// </summary>
    public static void RegisterPixelArt(TMP_SpriteAsset spriteAsset)
    {
        if (spriteAsset)
        {
            PixelArtAssets.Add(spriteAsset.name);
        }
    }

    /// <summary>
    /// Local scale of the text used to measure the sprites, set for a text whose scale is animated (e.g. a pulse):
    /// the sprites keep the size measured at this scale instead of being resized on each frame. Null = current scale.
    /// </summary>
    public Vector3? ReferenceLocalScale { get; set; }

    /// <summary>
    /// Called when the size of the sprites changes (e.g. to resize a background fitting the text).
    /// </summary>
    public event Action SpriteSizeChanged;

    /// <summary>
    /// Adds the component to <paramref name="text"/> when <paramref name="value"/> displays sprites, and resizes its
    /// sprites right away (call it after setting the text, before measuring the text).
    /// Returns the component, null when the text has no sprite.
    /// </summary>
    public static UiPixelPerfectSprites Ensure(TMP_Text text, string value)
    {
        if (!Application.isPlaying || !text || PixelArtAssets.Count == 0 || string.IsNullOrEmpty(value) || value.IndexOf(SpriteTag, StringComparison.Ordinal) < 0)
        {
            return null;
        }

        if (!text.TryGetComponent<UiPixelPerfectSprites>(out var component))
        {
            component = text.gameObject.AddComponent<UiPixelPerfectSprites>();
        }

        component.UpdateNow();

        return component;
    }

    /// <summary>
    /// Measures the sprites and applies their size now instead of at the end of the frame.
    /// </summary>
    public void UpdateNow()
    {
        if (!_text)
        {
            _text = GetComponent<TMP_Text>();
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        if (!ReferenceEquals(_text.textPreprocessor, this))
        {
            _text.textPreprocessor = this;
        }

        Measure();
    }

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        _text.textPreprocessor = this;
        _measuredText = null;
        _text.SetAllDirty();
    }

    private void OnDisable()
    {
        if (ReferenceEquals(_text.textPreprocessor, this))
        {
            _text.textPreprocessor = null;
        }
    }

    private void LateUpdate()
    {
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        var scale = transform.lossyScale;

        // Measured again when the text, its size, its rect or the screen changes
        if (ReferenceEquals(_measuredText, _text.text) && Mathf.Approximately(_measuredFontSize, _text.fontSize) &&
            screenSize == _measuredScreenSize && _text.rectTransform.rect.size == _measuredRectSize && (scale == _measuredScale || ReferenceLocalScale.HasValue))
        {
            return;
        }

        Measure();
    }

    private void Measure()
    {
        _measuredText = _text.text;
        _measuredFontSize = _text.fontSize;
        _measuredScreenSize = new Vector2Int(Screen.width, Screen.height);
        _measuredScale = transform.lossyScale;
        _measuredRectSize = _text.rectTransform.rect.size;
        UpdateSpriteSize();
    }

    /// <summary>
    /// Measures the first pixel art sprite on screen and computes the font size displaying it at least at its native size.
    /// </summary>
    private void UpdateSpriteSize()
    {
        if (_text.text.IndexOf(SpriteTag, StringComparison.Ordinal) < 0)
        {
            return;
        }

        var screenPerLocal = GetScreenPerLocal();

        if (screenPerLocal <= 0f)
        {
            return;
        }

        var previousSize = _spriteSize;
        var previousOffset = _spriteOffset;

        // An enlarged sprite shrinks an auto sized text: measured without it, to know the normal size of the letters
        if (_text.enableAutoSizing)
        {
            _spriteSize = 0f;
            _spriteOffset = 0f;
        }

        _text.ForceMeshUpdate();

        var info = _text.textInfo;

        for (var i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];

            if (character.elementType != TMP_TextElementType.Sprite || !character.isVisible || !IsPixelArt(character.textElement))
            {
                continue;
            }

            var nativeHeight = character.textElement.glyph.glyphRect.height;
            var localHeight = character.vertex_TL.position.y - character.vertex_BL.position.y;

            if (nativeHeight <= 0 || localHeight <= 0f || character.pointSize <= 0f)
            {
                break;
            }

            // Screen pixels per font size unit, the same for any size of this sprite
            var screenPerPoint = localHeight * screenPerLocal / character.pointSize;
            // Below its native size at the size of the text, the sprite is enlarged to it (some lines are lost below),
            // otherwise it keeps the size of the text (0 = no size tag)
            var scale = screenPerPoint * _text.fontSize / nativeHeight;
            var spriteSize = scale < 1f ? nativeHeight / screenPerPoint : 0f;

            if (spriteSize > 0f && _text.enableAutoSizing)
            {
                spriteSize = Mathf.Min(spriteSize, GetMaxAutoSizedSpriteSize(character));
            }

            var spriteOffset = GetSpriteOffset(character, spriteSize);

            if (!Mathf.Approximately(spriteSize, _spriteSize) || !Mathf.Approximately(spriteOffset, _spriteOffset))
            {
                var letterSize = _text.fontSize;

                ApplySpriteSize(spriteSize, spriteOffset);

                // The letters become too small next to the sprite: the sprite keeps the size of the text
                if (_text.enableAutoSizing && _text.fontSize < letterSize * MinLetterSizeRatio && HasVisibleLetter())
                {
                    ApplySpriteSize(0f, 0f);
                }
            }

            break;
        }

        _measuredFontSize = _text.fontSize;

        if (!Mathf.Approximately(previousSize, _spriteSize) || !Mathf.Approximately(previousOffset, _spriteOffset))
        {
            SpriteSizeChanged?.Invoke();
        }
    }

    private void ApplySpriteSize(float spriteSize, float spriteOffset)
    {
        _spriteSize = spriteSize;
        _spriteOffset = spriteOffset;
        _text.SetAllDirty();
        _text.ForceMeshUpdate();
    }

    /// <summary>
    /// Vertical offset (em of the text) moving a sprite enlarged to <paramref name="spriteSize"/> down so its center
    /// stays where it is at the size of the text: an enlarged sprite grows up from the baseline, the letters would end
    /// up at its bottom. The center above the baseline is proportional to the sprite size and does not depend on the
    /// offset already applied (the baseline of the sprite includes it).
    /// </summary>
    private float GetSpriteOffset(TMP_CharacterInfo character, float spriteSize)
    {
        var fontSize = _text.fontSize;
        // Local units of 1 em of the text (TMP: font size, x0.1 for a non orthographic text)
        var localPerEm = fontSize * (_text.isOrthographic ? 1f : 0.1f);

        if (spriteSize <= fontSize || localPerEm <= 0f || !HasVisibleLetter())
        {
            return 0f;
        }

        var center = (character.vertex_TL.position.y + character.vertex_BL.position.y) * 0.5f - character.baseLine;
        var centerPerPoint = center / character.pointSize;

        return -(spriteSize - fontSize) * centerPerPoint / localPerEm;
    }

    /// <summary>
    /// The text displays a visible character that is not a sprite (a text with only key icons keeps them on the baseline).
    /// </summary>
    private bool HasVisibleLetter()
    {
        var info = _text.textInfo;

        for (var i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];

            if (character.isVisible && character.elementType != TMP_TextElementType.Sprite)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Biggest sprite size whose line still fits in the height of an auto sized text. The size tag is absolute, so the
    /// auto size cannot shrink the sprite: a line taller than the text would shrink the rest of the text to its minimum.
    /// The line height is measured at the current size of the sprite (proportional to it when the sprite is the tallest
    /// element of the line, smaller otherwise, which only gives a lower limit).
    /// </summary>
    private float GetMaxAutoSizedSpriteSize(TMP_CharacterInfo character)
    {
        var line = _text.textInfo.lineInfo[character.lineNumber];
        var lineHeight = line.ascender - line.descender;
        var margin = _text.margin;
        var availableHeight = _text.rectTransform.rect.height - margin.y - margin.w;

        if (lineHeight <= 0f || availableHeight <= 0f)
        {
            return float.MaxValue;
        }

        return character.pointSize * availableHeight / lineHeight;
    }

    private static bool IsPixelArt(TMP_TextElement element)
    {
        return element != null && element.textAsset && PixelArtAssets.Contains(element.textAsset.name);
    }

    /// <summary>
    /// Screen pixels per local unit of the text (vertical).
    /// </summary>
    private float GetScreenPerLocal()
    {
        var canvas = _text.canvas;
        // Without canvas (world space text): rendered by the main camera
        var camera = !canvas ? Camera.main : canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        var bottom = RectTransformUtility.WorldToScreenPoint(camera, transform.TransformPoint(Vector3.zero));
        var top = RectTransformUtility.WorldToScreenPoint(camera, transform.TransformPoint(Vector3.up));
        var screenPerLocal = Mathf.Abs(top.y - bottom.y);

        // Measured as if the text had its reference scale
        if (ReferenceLocalScale.HasValue && Mathf.Abs(transform.localScale.y) > 0.0001f)
        {
            screenPerLocal *= ReferenceLocalScale.Value.y / transform.localScale.y;
        }

        return screenPerLocal;
    }

    /// <summary>
    /// Adds a size tag around the pixel art sprite tags: named with a registered asset, or unnamed when the default
    /// sprite asset of the text is registered.
    /// </summary>
    public string PreprocessText(string text)
    {
        if (_spriteSize <= 0f || string.IsNullOrEmpty(text) || text.IndexOf(SpriteTag, StringComparison.Ordinal) < 0)
        {
            return text;
        }

        var isDefaultPixelArt = IsDefaultPixelArt(_text);
        var size = _spriteSize.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var hasOffset = Mathf.Abs(_spriteOffset) >= 0.001f;
        var offset = hasOffset ? _spriteOffset.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : null;
        var copied = 0;
        var start = text.IndexOf(SpriteTag, StringComparison.Ordinal);

        Builder.Clear();

        while (start >= 0)
        {
            var end = text.IndexOf('>', start);

            if (end < 0)
            {
                break;
            }

            if (IsPixelArtTag(text, start, end, isDefaultPixelArt))
            {
                Builder.Append(text, copied, start - copied);

                if (hasOffset)
                {
                    // Outside of the size tag: em of the text
                    Builder.Append("<voffset=").Append(offset).Append("em>");
                }

                Builder.Append("<size=").Append(size).Append('>');
                Builder.Append(text, start, end + 1 - start);
                Builder.Append("</size>");

                if (hasOffset)
                {
                    Builder.Append("</voffset>");
                }
                copied = end + 1;
            }

            start = text.IndexOf(SpriteTag, end + 1, StringComparison.Ordinal);
        }

        if (copied == 0)
        {
            return text;
        }

        Builder.Append(text, copied, text.Length - copied);

        return Builder.ToString();
    }

    /// <summary>
    /// The sprite tag between <paramref name="start"/> and <paramref name="end"/> uses a registered asset:
    /// &lt;sprite="Asset" ...&gt; with a registered name, or a tag of the default asset (&lt;sprite=1&gt;,
    /// &lt;sprite name="x"&gt;) when the default asset is registered.
    /// </summary>
    private static bool IsPixelArtTag(string text, int start, int end, bool isDefaultPixelArt)
    {
        var assetQuote = start + SpriteTag.Length + 1;
        var hasAssetName = assetQuote < end && text[assetQuote - 1] == '=' && text[assetQuote] == '"';

        return hasAssetName ? IsAssetName(text, assetQuote, end) : isDefaultPixelArt;
    }

    /// <summary>
    /// The quoted value starting at <paramref name="quote"/> is a registered asset name.
    /// </summary>
    private static bool IsAssetName(string text, int quote, int end)
    {
        var close = text.IndexOf('"', quote + 1, end - quote - 1);

        if (close < 0)
        {
            return false;
        }

        foreach (var asset in PixelArtAssets)
        {
            if (close - quote - 1 == asset.Length && string.Compare(text, quote + 1, asset, 0, asset.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return true;
            }
        }

        return false;
    }
}
