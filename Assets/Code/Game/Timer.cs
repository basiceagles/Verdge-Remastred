using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Timer : MonoBehaviour
{
    public static Timer Instance { get; private set; }

    [Header("Countdown Settings")]
    [SerializeField] private int minutes = 1;
    [SerializeField] private int seconds = 0;
    [SerializeField] private int milliseconds = 0;
    [SerializeField] private int thresholdSeconds = 10;
    [SerializeField] private string deadSceneName = "TimerDead";

    [Header("TextMeshPro Display")]
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color thresholdColor = Color.red;
    [SerializeField] private bool autoUpdateText = true;

    private float totalTimeInSeconds;
    public float currentTime;
    private Coroutine countdownCoroutine;
    private bool isThresholdCalled = false;
    private bool isBelowThresholdCalled = false;

    private GameObject targetMusicManager;
    private AudioSource musicManagerAS;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }

        CalculateTotalTime();

        targetMusicManager = GameObject.Find("MusicManager");
        if (targetMusicManager != null)
        {
            musicManagerAS = targetMusicManager.GetComponent<AudioSource>();
        }

        if (timerText != null)
        {
            timerText.text = "SAFE";
        }
    }

    /// <summary>
    /// Starts the countdown timer
    /// </summary>
    public void StartCountdown()
    {
        StopCountdown();

        isThresholdCalled = false;
        isBelowThresholdCalled = false;
        CalculateTotalTime();
        currentTime = totalTimeInSeconds;

        countdownCoroutine = StartCoroutine(CountdownCoroutine());
        UpdateCountdownDisplay();
    }

    public void StartCountdown(int customMinutes, int customSeconds = 0, int customMilliseconds = 0)
    {
        minutes = customMinutes;
        seconds = customSeconds;
        milliseconds = customMilliseconds;
        StartCountdown();
    }

    public void AddTime(float timeInSeconds)
    {
        currentTime += timeInSeconds;
        UpdateCountdownDisplay();
    }

    /// <summary>
    /// Permanently increases the countdown length. The added time also applies
    /// to the current countdown if one is running.
    /// </summary>
    public void AddMaxTime(float timeInSeconds)
    {
        float newTotalTime = totalTimeInSeconds + timeInSeconds;

        minutes = Mathf.FloorToInt(newTotalTime / 60f);
        seconds = Mathf.FloorToInt(newTotalTime % 60f);
        milliseconds = Mathf.FloorToInt((newTotalTime * 1000f) % 1000f);

        totalTimeInSeconds = newTotalTime;
        currentTime += timeInSeconds;
        UpdateCountdownDisplay();
    }

    private IEnumerator CountdownCoroutine()
    {
        while (currentTime > 0)
        {
            CheckThresholdConditions();

            currentTime -= Time.deltaTime;
            currentTime = Mathf.Max(0, currentTime);

            UpdateCountdownDisplay();

            yield return null;
        }

        OnCountdownComplete();
        countdownCoroutine = null;
    }

    private void CheckThresholdConditions()
    {
        if (currentTime <= thresholdSeconds && currentTime > 0)
        {
            OnCountdownUnderThreshold();
        }
        else if (currentTime > thresholdSeconds)
        {
            OnCountdownAboveThreshold();
        }

        if (currentTime <= thresholdSeconds && !isBelowThresholdCalled)
        {
            OnCountdownBelowThreshold();
            isBelowThresholdCalled = true;
        }
    }

    private void UpdateCountdownDisplay()
    {
        string formattedTime = FormatTime(currentTime);

        if (autoUpdateText)
        {
            UpdateTimerText(formattedTime);
        }
    }

    private void OnCountdownUnderThreshold()
    {
        if (timerText != null)
        {
            timerText.color = thresholdColor;
        }

        if (musicManagerAS != null)
        {
            musicManagerAS.pitch = 1.1f;
        }
    }

    private void OnCountdownAboveThreshold()
    {
        if (timerText != null)
        {
            timerText.color = normalColor;
        }

        if (musicManagerAS != null)
        {
            musicManagerAS.pitch = 1.0f;
        }
    }

    private void OnCountdownBelowThreshold()
    {
        Debug.Log("Warning: Time below threshold!");
    }

    private void OnCountdownComplete()
    {
        Debug.Log("Countdown complete!");

        if (musicManagerAS != null)
        {
            musicManagerAS.pitch = 1.0f;
        }

        if (!string.IsNullOrEmpty(deadSceneName))
        {
            SceneManager.LoadScene(deadSceneName);
        }
    }

    private void UpdateTimerText(string timeString)
    {
        if (timerText != null)
        {
            timerText.text = timeString;
        }
    }

    private string FormatTime(float timeInSeconds)
    {
        int mins = Mathf.FloorToInt(timeInSeconds / 60f);
        int secs = Mathf.FloorToInt(timeInSeconds % 60f);
        int millis = Mathf.FloorToInt((timeInSeconds * 100f) % 100f);

        return $"{mins:00}:{secs:00}:{millis:00}";
    }

    public void StopAndReset()
    {
        if (countdownCoroutine != null)
        {
            StopCoroutine(countdownCoroutine);
            countdownCoroutine = null;
        }

        CalculateTotalTime();
        currentTime = totalTimeInSeconds;
        isThresholdCalled = false;
        isBelowThresholdCalled = false;

        if (timerText != null)
        {
            timerText.color = normalColor;
            timerText.text = "SAFE";
        }

        if (musicManagerAS != null)
        {
            musicManagerAS.pitch = 1.0f;
        }
    }

    public void StopCountdown()
    {
        if (countdownCoroutine != null)
        {
            StopCoroutine(countdownCoroutine);
            countdownCoroutine = null;
        }
    }

    private void CalculateTotalTime()
    {
        totalTimeInSeconds = (minutes * 60f) + seconds + (milliseconds / 1000f);
    }
}
