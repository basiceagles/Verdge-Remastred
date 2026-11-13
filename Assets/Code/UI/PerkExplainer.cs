using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using UnityEngine.Localization;

/// <summary>
/// Hover explainer panel for a perk. Shows the perk name, stable-coins modifier,
/// description and a looped video clip. Stays inside the "body" bounds.
/// Attach to the PreviewGameObject.
/// </summary>
[DisallowMultipleComponent]
public class PerkExplainer : MonoBehaviour
{
    [Header("Bounds")]
    [Tooltip("The 'body' RectTransform the preview must stay inside. Auto-found by name 'body'.")]
    [SerializeField] private RectTransform bounds;

    [Header("Text")]
    [Tooltip("TMP for the perk name. Auto-found by name 'PerkExplainerName'.")]
    [SerializeField] private TextMeshProUGUI nameText;

    [Tooltip("TMP for the stable-coins modifier. Auto-found by name 'PerkExplainerSC'.")]
    [SerializeField] private TextMeshProUGUI scText;

    [Tooltip("TMP for the description. Auto-found by name 'PerkExplainerDesc'.")]
    [SerializeField] private TextMeshProUGUI descText;

    [Header("Video")]
    [Tooltip("VideoPlayer that plays the looped clip into a RenderTexture.")]
    [SerializeField] private VideoPlayer videoPlayer;

    [Tooltip("RawImage that displays the RenderTexture.")]
    [SerializeField] private RawImage videoRawImage;

    [Header("Colors")]
    [SerializeField] private Color positiveColor = new Color(0.2f, 0.8f, 0.2f, 1f);
    [SerializeField] private Color negativeColor = new Color(0.9f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color zeroColor = Color.white;

    private RectTransform rectTransform;
    private Canvas canvas;
    private int hoverCount;

    private void Awake()
    {
        ResolveReferences();

        // Spawn hidden; Show() activates it on hover.
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        rectTransform = GetComponent<RectTransform>();

        if (bounds == null)
        {
            Transform found = FindAncestorOrScene("body");
            if (found != null)
            {
                bounds = found.GetComponent<RectTransform>();
            }
        }

        if (nameText == null)
        {
            Transform t = FindChildByName(transform.root, "PerkExplainerName");
            if (t != null) nameText = t.GetComponent<TextMeshProUGUI>();
        }
        if (scText == null)
        {
            Transform t = FindChildByName(transform.root, "PerkExplainerSC");
            if (t != null) scText = t.GetComponent<TextMeshProUGUI>();
        }
        if (descText == null)
        {
            Transform t = FindChildByName(transform.root, "PerkExplainerDesc");
            if (t != null) descText = t.GetComponent<TextMeshProUGUI>();
        }

        if (videoPlayer == null)
        {
            videoPlayer = GetComponentInChildren<VideoPlayer>(true);
        }
        if (videoRawImage == null)
        {
            videoRawImage = GetComponentInChildren<RawImage>(true);
        }

        canvas = GetComponentInParent<Canvas>();
    }

    public void Show(PerkDefinition perk, RectTransform buttonRect)
    {
        if (perk == null)
        {
            return;
        }

        ResolveReferences();

        hoverCount++;
        if (hoverCount == 1 && !gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        // Name
        if (nameText != null)
        {
            string name = perk.perkName != null ? perk.perkName.GetLocalizedString() : string.Empty;
            if (string.IsNullOrEmpty(name)) name = perk.perkId;
            nameText.text = name;
        }

        // Stable coins modifier
        int scTotal = 0;
        if (perk.effects != null)
        {
            foreach (PerkEffect effect in perk.effects)
            {
                if (effect != null && effect.effectType == PerkEffectType.AddStableCoinsModifier)
                {
                    scTotal += effect.effectAmount;
                }
            }
        }
        if (scText != null)
        {
            string sign = scTotal > 0 ? "+" : string.Empty;
            scText.text = sign + scTotal + "% Stable Coins";
            scText.color = scTotal > 0 ? positiveColor : (scTotal < 0 ? negativeColor : zeroColor);
        }

        // Description (unique explainer description)
        if (descText != null)
        {
            LocalizedString descRef = perk.perkExplainerDescription;
            string desc = descRef != null ? descRef.GetLocalizedString() : string.Empty;
            if (string.IsNullOrEmpty(desc) && perk.perkDescription != null)
            {
                // Fall back to the perk description if no explainer-specific one is set.
                desc = perk.perkDescription.GetLocalizedString();
            }
            descText.text = desc;
        }

        // Video: always play the (looped) clip when the preview appears.
        if (videoPlayer != null)
        {
            videoPlayer.clip = perk.explanationVideo;
            videoPlayer.isLooping = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;

            // Resolve target texture: prefer the VideoPlayer's, then the RawImage's.
            if (videoPlayer.targetTexture == null && videoRawImage != null && videoRawImage.texture is RenderTexture rt)
            {
                videoPlayer.targetTexture = rt;
            }

            if (videoRawImage != null && videoPlayer.targetTexture != null)
            {
                videoRawImage.texture = videoPlayer.targetTexture;
                videoRawImage.enabled = true;
            }

            if (perk.explanationVideo != null)
            {
                if (videoPlayer.targetTexture == null)
                {
                    Debug.LogWarning("PerkExplainer: VideoPlayer.targetTexture (RenderTexture) is not assigned. " +
                                     "Assign a RenderTexture to the VideoPlayer and the RawImage.", this);
                }

                videoPlayer.Stop();
                videoPlayer.prepareCompleted -= OnVideoPrepared;
                videoPlayer.prepareCompleted += OnVideoPrepared;
                videoPlayer.errorReceived -= OnVideoError;
                videoPlayer.errorReceived += OnVideoError;
                videoPlayer.Prepare();
            }
            else
            {
                videoPlayer.Stop();
                if (videoRawImage != null) videoRawImage.enabled = false;
                Debug.LogWarning("PerkExplainer: no explanation video assigned for this perk.", this);
            }
        }
        else
        {
            Debug.LogWarning("PerkExplainer: VideoPlayer not found. Add a VideoPlayer component (child of this object).", this);
        }

        PositionOn(buttonRect);
    }

    public void Hide()
    {
        hoverCount = Mathf.Max(0, hoverCount - 1);
        if (hoverCount == 0 && gameObject.activeSelf)
        {
            gameObject.SetActive(false);
            if (videoPlayer != null)
            {
                videoPlayer.Stop();
            }
        }
    }

    private void PositionOn(RectTransform buttonRect)
    {
        if (rectTransform == null || bounds == null || buttonRect == null)
        {
            return;
        }

        // Make sure layout sizes are up to date (the preview was just activated).
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(bounds);

        // Match the preview's center to the button's center (world space), then
        // clamp so the preview never leaves the 'body' bounds.
        Vector3 buttonWorldCenter = buttonRect.position;

        // Work in the bounds' local space.
        Vector3 localCenter = bounds.InverseTransformPoint(buttonWorldCenter);

        Rect bRect = bounds.rect;
        float halfW = rectTransform.rect.width * 0.5f;
        float halfH = rectTransform.rect.height * 0.5f;

        float minX = bRect.xMin + halfW;
        float maxX = bRect.xMax - halfW;
        float minY = bRect.yMin + halfH;
        float maxY = bRect.yMax - halfH;

        // If the preview is larger than the bounds, keep it centered.
        if (minX > maxX) localCenter.x = bRect.center.x;
        else localCenter.x = Mathf.Clamp(localCenter.x, minX, maxX);
        if (minY > maxY) localCenter.y = bRect.center.y;
        else localCenter.y = Mathf.Clamp(localCenter.y, minY, maxY);

        rectTransform.position = bounds.TransformPoint(localCenter);
    }

    private void OnVideoPrepared(VideoPlayer vp)
    {
        vp.prepareCompleted -= OnVideoPrepared;
        vp.errorReceived -= OnVideoError;
        if (vp.targetTexture != null && videoRawImage != null)
        {
            videoRawImage.texture = vp.targetTexture;
            videoRawImage.enabled = true;
        }
        vp.Play();
    }

    private void OnVideoError(VideoPlayer vp, string message)
    {
        Debug.LogError("PerkExplainer: video error: " + message, this);
    }

    private static Transform FindChildByName(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        foreach (Transform child in parent)
        {
            if (string.Equals(child.name, childName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }

            Transform found = FindChildByName(child, childName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private Transform FindAncestorOrScene(string name)
    {
        // Search ancestors first (body is likely a parent).
        Transform current = transform.parent;
        while (current != null)
        {
            if (string.Equals(current.name, name, StringComparison.OrdinalIgnoreCase))
            {
                return current;
            }
            current = current.parent;
        }

        // Fall back to a scene-wide search.
        GameObject found = GameObject.Find(name);
        return found != null ? found.transform : null;
    }
}
