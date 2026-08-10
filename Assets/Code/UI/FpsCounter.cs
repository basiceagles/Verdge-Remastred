using TMPro;
using UnityEngine;

/// <summary>
/// Displays the current frames-per-second in a TMP_Text.
///
/// Add this component to the FpsCounterUI object (the one that holds the
/// FPS label and the value text).
///
/// The FPS on/off toggle in Settings already shows and hides that same
/// FpsCounterUI object, so this component needs no extra wiring: while
/// the object is disabled the toggle hides it, and when it is re-enabled
/// the counter keeps running.
///
/// The value uses Time.unscaledDeltaTime, so the readout stays accurate
/// even when the game is paused.
/// </summary>
public class FpsCounter : MonoBehaviour
{
    [Header("References")]

    [Tooltip(
        "Text that receives the FPS number. " +
        "Auto-found on this object when empty."
    )]
    [SerializeField]
    private TMP_Text fpsText;


    [Header("Smoothing")]

    [Tooltip(
        "How strongly recent frames affect the displayed value (0..1). " +
        "Lower = smoother readout but slower to react."
    )]
    [Range(0.01f, 0.5f)]
    [SerializeField]
    private float smoothing = 0.1f;


    [Tooltip(
        "How often the text is refreshed, in seconds. " +
        "Higher = less UI layout work per second."
    )]
    [Range(0.05f, 1f)]
    [SerializeField]
    private float updateInterval = 0.25f;


    private float currentFps;

    private float nextUpdateTime;

    private bool hasFirstSample;


    private void Awake()
    {
        if (fpsText == null)
        {
            fpsText =
                GetComponent<TMP_Text>();
        }
    }


    private void Update()
    {
        if (fpsText == null)
            return;


        float instantaneousFps =
            Time.unscaledDeltaTime > 0f
            ? 1f / Time.unscaledDeltaTime
            : 0f;


        if (!hasFirstSample)
        {
            currentFps =
                instantaneousFps;

            hasFirstSample = true;
        }
        else
        {
            currentFps =
                Mathf.Lerp(
                    currentFps,
                    instantaneousFps,
                    smoothing
                );
        }


        if (Time.unscaledTime < nextUpdateTime)
            return;


        nextUpdateTime =
            Time.unscaledTime
            + updateInterval;


        fpsText.text =
            Mathf.RoundToInt(
                currentFps
            ).ToString();
    }
}
