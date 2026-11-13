using UnityEngine;

/// <summary>
/// Copies the size (width/height) of one RectTransform onto another.
/// Works in both the editor and play mode. Useful for mirroring the size
/// produced by a ContentSizeFitter on a source object onto a target object.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class CopyRectTransformSize : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("RectTransform whose size will be copied.")]
    [SerializeField] private RectTransform source;

    [Header("Target")]
    [Tooltip("RectTransform that will receive the copied size.")]
    [SerializeField] private RectTransform target;

    [Header("Options")]
    [Tooltip("Copy the width (sizeDelta.x).")]
    [SerializeField] private bool copyWidth = true;

    [Tooltip("Copy the height (sizeDelta.y).")]
    [SerializeField] private bool copyHeight = true;

    [Tooltip("Also copy the anchored position.")]
    [SerializeField] private bool copyPosition = false;

    [Tooltip("Copy every frame. Disable to copy only when 'Copy Now' is pressed.")]
    [SerializeField] private bool copyEveryFrame = true;

    private void Reset()
    {
        target = GetComponent<RectTransform>();
    }

    private void OnValidate()
    {
        if (target == null)
        {
            target = GetComponent<RectTransform>();
        }
    }

    private void LateUpdate()
    {
        if (!copyEveryFrame)
        {
            return;
        }

        Copy();
    }

    [ContextMenu("Copy Now")]
    public void Copy()
    {
        if (source == null || target == null)
        {
            return;
        }

        Vector2 size = target.sizeDelta;
        if (copyWidth)
        {
            size.x = source.sizeDelta.x;
        }
        if (copyHeight)
        {
            size.y = source.sizeDelta.y;
        }
        target.sizeDelta = size;

        if (copyPosition)
        {
            target.anchoredPosition = source.anchoredPosition;
        }
    }
}
