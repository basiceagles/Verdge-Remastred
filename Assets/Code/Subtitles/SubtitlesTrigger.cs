using UnityEngine;

/// <summary>
/// Starts a SubtitlesData sequence through SubtitlesSystem. It is not driven
/// by a collider; call PlaySubtitles from elsewhere (e.g. a UnityEvent) when
/// the subtitles should start.
/// </summary>
public class SubtitlesTrigger : MonoBehaviour
{
    [Header("Subtitles")]
    [Tooltip("Subtitles to play")]
    [SerializeField] private SubtitlesData subtitlesData;

    [Tooltip("The subtitles system to drive. If empty, one is found in the scene.")]
    [SerializeField] private SubtitlesSystem subtitlesSystem;

    private void Awake()
    {
        if (subtitlesSystem == null)
        {
            subtitlesSystem = FindFirstObjectByType<SubtitlesSystem>();
        }
    }

    /// <summary>
    /// Starts the assigned subtitles. Used by the debug button and by external
    /// callers (e.g. UnityEvents).
    /// </summary>
    public void PlaySubtitles()
    {
        if (subtitlesData == null)
        {
            Debug.LogWarning("SubtitlesTrigger: no SubtitlesData assigned.", this);
            return;
        }

        if (subtitlesSystem == null)
        {
            Debug.LogError("SubtitlesTrigger: no SubtitlesSystem found in the scene.", this);
            return;
        }

        subtitlesSystem.Play(subtitlesData);
    }
}
