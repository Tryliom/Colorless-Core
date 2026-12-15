using System.Collections.Generic;
using TryliomUtility;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Image, optionally animated with a <see cref="TraditionalAnimation"/>, placed in the element with an alignment.
/// </summary>
public class UiImageElement : UiElement
{
    [SerializeField] private Image _image;

    private TraditionalAnimation _animation;
    private readonly List<Image> _layers = new ();
    private Vector2 _size;
    private bool _hasFixedHeight;

    public Image Image => _image;

    private void Update()
    {
        if (_animation == null || !_image)
        {
            return;
        }

        var sprite = _animation.GetNextSprite(Time.unscaledDeltaTime);

        if (sprite != _image.sprite)
        {
            _image.sprite = sprite;
        }
    }

    /// <summary>
    /// Displays <paramref name="sprite"/> and stops the animation.
    /// </summary>
    public UiImageElement SetSprite(Sprite sprite)
    {
        _animation = null;

        if (_image)
        {
            _image.sprite = sprite;
            _image.enabled = sprite;
        }

        UpdateLayout();

        return this;
    }

    /// <summary>
    /// Displays several sprites on top of each other (e.g. the color layers of a projectile) and stops the animation.
    /// </summary>
    public UiImageElement SetLayers(IReadOnlyList<UiImageLayer> layers)
    {
        SetSprite(layers is { Count: > 0 } ? layers[0].Sprite : null);
        UiImageLayers.Apply(_image, layers, _layers);

        return this;
    }

    /// <summary>
    /// Plays <paramref name="animation"/> in loop (unscaled time). <paramref name="duration"/> is the duration of one loop,
    /// used when the time between sprites of the animation is 0. Only played in play mode, the first sprite is shown otherwise.
    /// </summary>
    public UiImageElement SetAnimation(TraditionalAnimation animation, float duration)
    {
        if (animation == null || animation.Sprites == null || animation.Sprites.Count == 0)
        {
            _animation = null;

            return this;
        }

        SetSprite(animation.Sprites[0]);

        if (Application.isPlaying)
        {
            _animation = animation.Clone();
            _animation.Init(Mathf.Max(0.01f, duration));
        }

        return this;
    }

    public UiImageElement SetColor(Color color)
    {
        if (_image)
        {
            _image.color = color;
        }

        return this;
    }

    /// <summary>
    /// Size of the image in pixels, 0 = size of the sprite on this axis.
    /// </summary>
    public UiImageElement SetSize(Vector2 size)
    {
        _size = size;
        UpdateLayout();

        return this;
    }

    public UiImageElement SetPreserveAspect(bool preserveAspect)
    {
        if (_image)
        {
            _image.preserveAspect = preserveAspect;
        }

        return this;
    }

    /// <summary>
    /// Position of the image in the element.
    /// </summary>
    public UiImageElement SetAlignment(TextAnchor alignment)
    {
        if (!_image)
        {
            return this;
        }

        var index = (int) alignment;
        var anchor = new Vector2(index % 3 * 0.5f, 1f - index / 3 * 0.5f);
        var rect = _image.rectTransform;

        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = Vector2.zero;

        return this;
    }

    /// <summary>
    /// The image gets its size, the element uses it as preferred size (its width can still be stretched by the layout).
    /// </summary>
    private void UpdateLayout()
    {
        if (!_image)
        {
            return;
        }

        var sprite = _image.sprite;
        var spriteSize = sprite ? sprite.rect.size : Vector2.zero;
        var size = new Vector2(_size.x > 0f ? _size.x : spriteSize.x, _size.y > 0f ? _size.y : spriteSize.y);

        _image.rectTransform.sizeDelta = size;

        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredWidth = size.x;
        layoutElement.minWidth = size.x;

        // A fixed height (definition Height) is kept
        if (!_hasFixedHeight)
        {
            layoutElement.preferredHeight = size.y;
            layoutElement.minHeight = size.y;
        }
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        _hasFixedHeight = definition.Height > 0f;
        base.ApplyDefinition(definition);

        if (definition is not UiImageDefinition imageDefinition)
        {
            return;
        }

        _size = imageDefinition.Size;
        SetColor(imageDefinition.Color);
        SetPreserveAspect(imageDefinition.PreserveAspect);
        SetAlignment(imageDefinition.Alignment);

        var animation = imageDefinition.Animation;

        if (imageDefinition.Animated && animation != null && animation.Sprites != null && animation.Sprites.Count > 0)
        {
            SetAnimation(animation, imageDefinition.AnimationDuration);
        }
        else
        {
            SetSprite(imageDefinition.Sprite);
        }
    }
}
