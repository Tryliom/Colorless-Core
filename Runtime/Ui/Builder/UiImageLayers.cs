using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One sprite of an image made of several sprites drawn on top of each other (e.g. the color layers of a projectile).
/// </summary>
public readonly struct UiImageLayer
{
    public readonly Sprite Sprite;
    public readonly Color Color;

    public UiImageLayer(Sprite sprite, Color color)
    {
        Sprite = sprite;
        Color = color;
    }

    public UiImageLayer(Sprite sprite) : this(sprite, Color.white) {}
}

/// <summary>
/// Displays layered images in a UI <see cref="Image"/>: the first layer in the image itself,
/// the next ones in copies stretched over it (created when needed and reused).
/// </summary>
public static class UiImageLayers
{
    /// <summary>
    /// Shows <paramref name="layers"/> in <paramref name="baseImage"/>, the copies being kept in <paramref name="extras"/>.
    /// Null or empty layers hide the extra layers and leave the base image as it is.
    /// </summary>
    public static void Apply(Image baseImage, IReadOnlyList<UiImageLayer> layers, List<Image> extras)
    {
        if (!baseImage)
        {
            return;
        }

        var count = layers?.Count ?? 0;

        if (count > 0)
        {
            baseImage.sprite = layers[0].Sprite;
            baseImage.color = layers[0].Color;
        }

        for (var i = 1; i < count; i++)
        {
            var index = i - 1;

            if (index >= extras.Count)
            {
                extras.Add(CreateLayer(baseImage, index));
            }

            var layer = extras[index];

            layer.sprite = layers[i].Sprite;
            layer.color = layers[i].Color;
            layer.enabled = layers[i].Sprite;
        }

        // Unused copies of a previous image with more layers
        for (var i = Mathf.Max(0, count - 1); i < extras.Count; i++)
        {
            extras[i].enabled = false;
        }
    }

    private static Image CreateLayer(Image baseImage, int index)
    {
        var layerObject = new GameObject($"Layer {index + 2}", typeof(RectTransform));
        var rect = (RectTransform) layerObject.transform;
        var image = layerObject.AddComponent<Image>();

        // Child of the base image: follows its position and size
        rect.SetParent(baseImage.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image.preserveAspect = baseImage.preserveAspect;
        image.raycastTarget = false;

        return image;
    }
}
