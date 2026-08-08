using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoadingScreenManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text animationText;
    [SerializeField] private Slider progressBar;

    [Header("Fade")]
    [SerializeField] private float fadeDuration = 0.35f;

    [Header("Progress")]
    [SerializeField] private float progressSmoothSpeed = 2.5f;

    [Header("Animation")]
    [SerializeField] private float animationSpeed = 0.12f;

    [Header("Minimum Loading Time")]
    [SerializeField] private float minimumLoadingTime = 0.5f;

    private readonly string[] loadingFrames =
    {
        "---",
        "\\",
        "|",
        "/"
    };

    private AsyncOperation loadingOperation;

    private float targetProgress;
    private float displayedProgress;

    private void Start()
    {
        StartCoroutine(LoadTargetScene());
    }

    private IEnumerator LoadTargetScene()
    {
        string sceneToLoad = LoadingSceneData.SceneToLoad;

        if (string.IsNullOrEmpty(sceneToLoad))
        {
            Debug.LogError(
                "LoadingScreen: No target scene was provided."
            );

            yield break;
        }

        float startTime = Time.unscaledTime;

        targetProgress = 0f;
        displayedProgress = 0f;

        UpdateUI(0f);

        // Start loading animation.
        StartCoroutine(LoadingAnimation());

        // Fade in.
        yield return FadeIn();

        loadingOperation =
            SceneManager.LoadSceneAsync(sceneToLoad);

        if (loadingOperation == null)
        {
            Debug.LogError(
                $"LoadingScreen: Could not load '{sceneToLoad}'."
            );

            yield break;
        }

        // Don't activate the target scene yet.
        loadingOperation.allowSceneActivation = false;

        // Wait for loading to reach 90%.
        while (loadingOperation.progress < 0.9f)
        {
            targetProgress =
                Mathf.Clamp01(
                    loadingOperation.progress / 0.9f
                );

            yield return SmoothProgress();
        }

        // Scene is ready to activate.
        targetProgress = 1f;

        yield return SmoothProgress();

        // Keep loading screen visible for at least
        // the configured minimum amount of time.
        float elapsed =
            Time.unscaledTime - startTime;

        if (elapsed < minimumLoadingTime)
        {
            yield return new WaitForSecondsRealtime(
                minimumLoadingTime - elapsed
            );
        }

        // Allow Unity to activate the scene.
        loadingOperation.allowSceneActivation = true;

        while (!loadingOperation.isDone)
        {
            yield return null;
        }
    }

    private IEnumerator SmoothProgress()
    {
        while (displayedProgress < targetProgress)
        {
            displayedProgress = Mathf.MoveTowards(
                displayedProgress,
                targetProgress,
                progressSmoothSpeed *
                Time.unscaledDeltaTime
            );

            UpdateUI(displayedProgress);

            yield return null;
        }

        displayedProgress = targetProgress;

        UpdateUI(displayedProgress);
    }

    private void UpdateUI(float progress)
    {
        int percentage =
            Mathf.RoundToInt(progress * 100f);

        if (progressText != null)
        {
            progressText.text =
                $"Loading Progress: {percentage}%";
        }

        if (progressBar != null)
        {
            progressBar.value = progress;
        }
    }

    private IEnumerator LoadingAnimation()
    {
        int frame = 0;

        while (true)
        {
            if (animationText != null)
            {
                animationText.text =
                    loadingFrames[frame];
            }

            frame++;

            if (frame >= loadingFrames.Length)
                frame = 0;

            yield return new WaitForSecondsRealtime(
                animationSpeed
            );
        }
    }

    private IEnumerator FadeIn()
    {
        if (canvasGroup == null)
            yield break;

        canvasGroup.alpha = 0f;

        float time = 0f;

        while (time < fadeDuration)
        {
            time += Time.unscaledDeltaTime;

            float t =
                Mathf.Clamp01(
                    time / fadeDuration
                );

            t = t * t * (3f - 2f * t);

            canvasGroup.alpha =
                Mathf.Lerp(0f, 1f, t);

            yield return null;
        }

        canvasGroup.alpha = 1f;
    }
}