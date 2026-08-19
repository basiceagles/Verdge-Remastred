using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Displays subtitles on a single TextMeshProUGUI reference. Content is
/// supplied by callers (e.g. SubtitlesTrigger) through Play().
///
/// SubtitlesEnabled is a global toggle driven by the settings menu. While it
/// is off, the text stays hidden even if a subtitle sequence is still running.
/// </summary>
public class SubtitlesSystem : MonoBehaviour
{
    [Header("UI Reference")]
    [Tooltip("The TextMeshProUGUI that displays subtitle text")]
    [SerializeField] private TextMeshProUGUI subtitlesText;

    public static bool SubtitlesEnabled { get; set; } = true;

    private Coroutine playCoroutine;
    private bool isPlaying;

    private void Awake()
    {
        subtitlesText.gameObject.SetActive(false);

        if (subtitlesText == null)
        {
            subtitlesText = GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private void Update()
    {
        // If the toggle was turned off while subtitles were playing, hide them.
        if (!SubtitlesEnabled && subtitlesText != null && subtitlesText.gameObject.activeInHierarchy)
        {
            subtitlesText.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Starts playing the given subtitles. If a sequence is already running it
    /// is left untouched (trigger re-entry does not restart it).
    /// </summary>
    public void Play(SubtitlesData data)
    {
        if (data == null)
        {
            Debug.LogWarning("SubtitlesSystem: no SubtitlesData assigned.", this);
            return;
        }

        if (isPlaying)
        {
            return;
        }

        if (!SubtitlesEnabled)
        {
            Debug.LogWarning("SubtitlesSystem: subtitles are disabled in settings, so nothing will be shown.", this);
        }

        isPlaying = true;
        playCoroutine = StartCoroutine(PlayCoroutine(data));
    }

    /// <summary>
    /// Hides the subtitle text immediately without stopping the running
    /// sequence. Called when the player leaves the trigger.
    /// </summary>
    public void HideNow()
    {
        HideText();
    }

    /// <summary>
    /// Stops the running sequence and hides the text.
    /// </summary>
    public void Stop()
    {
        if (playCoroutine != null)
        {
            StopCoroutine(playCoroutine);
            playCoroutine = null;
        }

        isPlaying = false;
        HideText();
    }

    private IEnumerator PlayCoroutine(SubtitlesData data)
    {
        foreach (DialogueLine line in data.dialogueLines)
        {
            if (line == null)
            {
                continue;
            }

            string text = line.localizedText != null
                ? line.localizedText.GetLocalizedString()
                : string.Empty;

            ShowText(text);

            line.onLineStart?.Invoke();

            yield return new WaitForSeconds(Mathf.Max(0f, line.delayBeforeNextLine));
        }

        isPlaying = false;
        playCoroutine = null;
        HideText();
    }

    private void ShowText(string text)
    {
        if (subtitlesText == null)
        {
            return;
        }

        subtitlesText.text = text;

        if (SubtitlesEnabled)
        {
            subtitlesText.gameObject.SetActive(true);
        }
    }

    private void HideText()
    {
        if (subtitlesText == null)
        {
            return;
        }

        subtitlesText.gameObject.SetActive(false);
        subtitlesText.text = string.Empty;
    }
}
