using UnityEngine;
using UnityEngine.UI;

public class VerticalScrollController : MonoBehaviour
{
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private VerticalLayoutGroup verticalLayout;

    void Start()
    {
        EnsureTopLeftAlignment();
    }

    void Update()
    {
        if (content != null && content.hasChanged)
        {
            EnsureTopLeftAlignment();
            content.hasChanged = false;
        }
    }

    private void EnsureTopLeftAlignment()
    {
        if (verticalLayout != null)
        {
            verticalLayout.childAlignment = TextAnchor.UpperLeft;
        }

        if (content != null)
        {
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            content.pivot = new Vector2(0, 1);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(0, 1);
        }
    }

    [ContextMenu("Scroll To Top")]
    public void ScrollToTop()
    {
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    [ContextMenu("Scroll To New Item")]
    public void ScrollToNewItem()
    {
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}
