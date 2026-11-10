using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance { get; private set; }

    [Header("Audio Settings")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] audioClips;

    [Header("Reverb Zones")]
    [Tooltip("When enabled, music reacts to Audio Reverb Zones. The fixed AudioReverbFilter is disabled so it cannot mask the zone reverb.")]
    [SerializeField] private bool reactToReverbZones = false;

    [Header("Volume Settings")]
    [SerializeField] private float maxVolume = 1.0f;
    [SerializeField] private float fadeInDuration = 2.0f;

    [Header("Random Settings")]
    [SerializeField] private bool avoidRepeat = false;
    [SerializeField] private bool useShuffleSystem = true;

    [Header("Stop Effects")]
    [SerializeField] private bool useStopEffects = true;
    [SerializeField] private float fadeOutDuration = 2.0f;
    [SerializeField] private float reverbTailDuration = 1.5f;

    [Header("Playback Effects")]
    [SerializeField] private bool usePlaybackReverb = true;
    [SerializeField] private float playbackReverbDryLevel = 0f;
    [SerializeField] private float playbackReverbLevel = 198f;
    [SerializeField] private bool usePlaybackEcho = false;
    [SerializeField] private float playbackEchoWetMix = 0.1f;

    private int lastPlayedIndex = -1;
    private List<int> availableIndices = new List<int>();
    private List<int> playedIndices = new List<int>();
    private Coroutine fadeCoroutine;
    private AudioReverbFilter reverbFilter;
    private AudioEchoFilter echoFilter;

    private float stopReverbDryLevel;
    private float stopReverbLevel;
    private float stopEchoWetMix;
    private float stopEchoDryMix;
    private bool stopSettingsCaptured;

    private GameObject musicPlayingUI;
    private GameObject musicPlayingUITextTarget;
    private TextMeshProUGUI musicPlayingUIText;
    private Animator musicPlayingUITextAnimator;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    private void Start()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        reverbFilter = GetComponent<AudioReverbFilter>();
        echoFilter = GetComponent<AudioEchoFilter>();

        CaptureStopSettings();
        ApplyReverbZoneMode();
        ApplyPlaybackEffects();

        musicPlayingUI = GameObject.Find("MusicPlayingUI");
        if (musicPlayingUI != null)
        {
            musicPlayingUITextAnimator = musicPlayingUI.GetComponent<Animator>();
        }

        musicPlayingUITextTarget = GameObject.Find("MusicPlayingName");
        if (musicPlayingUITextTarget != null)
        {
            musicPlayingUIText = musicPlayingUITextTarget.GetComponent<TextMeshProUGUI>();
        }

        InitializeShuffleSystem();
    }

    private void InitializeShuffleSystem()
    {
        if (audioClips == null) return;

        availableIndices.Clear();
        playedIndices.Clear();

        for (int i = 0; i < audioClips.Length; i++)
        {
            availableIndices.Add(i);
        }

        ShuffleList(availableIndices);
    }

    public void PlayMusic()
    {
        if (audioClips == null || audioClips.Length == 0)
        {
            Debug.LogWarning("No audio clips assigned to MusicManager!");
            return;
        }

        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        int randomIndex = GetRandomClipIndex();

        if (audioSource != null)
        {
            ApplyReverbZoneMode();
            ApplyPlaybackEffects();

            audioSource.clip = audioClips[randomIndex];
            audioSource.volume = 0f;
            audioSource.Play();

            fadeCoroutine = StartCoroutine(FadeIn());
        }

        lastPlayedIndex = randomIndex;

        if (musicPlayingUITextAnimator != null)
        {
            musicPlayingUITextAnimator.SetTrigger("CallMusicPlayer");
        }

        if (musicPlayingUIText != null)
        {
            musicPlayingUIText.text = audioClips[randomIndex].name;
        }
    }

    public void StopPlayingMusic()
    {
        if (audioSource != null && audioSource.isPlaying)
        {
            if (useStopEffects && reverbFilter != null && echoFilter != null)
            {
                StartCoroutine(StopWithEffects());
            }
            else
            {
                audioSource.Stop();
                Debug.Log("Music stopped");
            }
        }
    }

    private IEnumerator FadeIn()
    {
        float timer = 0f;

        while (timer < fadeInDuration)
        {
            timer += Time.deltaTime;
            if (audioSource != null)
            {
                audioSource.volume = Mathf.Lerp(0f, maxVolume, timer / fadeInDuration);
            }
            yield return null;
        }

        if (audioSource != null)
        {
            audioSource.volume = maxVolume;
        }
    }

    private IEnumerator StopWithEffects()
    {
        ApplyStopEffects();

        float startVolume = audioSource != null ? audioSource.volume : maxVolume;
        float timer = 0f;

        while (timer < fadeOutDuration)
        {
            timer += Time.deltaTime;
            if (audioSource != null)
            {
                audioSource.volume = Mathf.Lerp(startVolume, 0f, timer / fadeOutDuration);
            }
            yield return null;
        }

        if (audioSource != null)
        {
            audioSource.volume = 0f;
        }

        yield return new WaitForSeconds(reverbTailDuration);

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = maxVolume;
        }

        ApplyPlaybackEffects();

        Debug.Log("Music stopped with effects");
    }

    private void CaptureStopSettings()
    {
        if (reverbFilter != null)
        {
            stopReverbDryLevel = reverbFilter.dryLevel;
            stopReverbLevel = reverbFilter.reverbLevel;
        }

        if (echoFilter != null)
        {
            stopEchoWetMix = echoFilter.wetMix;
            stopEchoDryMix = echoFilter.dryMix;
        }

        stopSettingsCaptured = true;
    }

    private void ApplyPlaybackEffects()
    {
        if (reverbFilter != null)
        {
            // A fixed reverb filter overrides reverb zones, so keep it off when zones are used.
            reverbFilter.enabled = usePlaybackReverb && !reactToReverbZones;

            if (reverbFilter.enabled)
            {
                reverbFilter.dryLevel = playbackReverbDryLevel;
                reverbFilter.reverbLevel = playbackReverbLevel;
            }
        }

        if (echoFilter != null)
        {
            echoFilter.enabled = usePlaybackEcho;

            if (usePlaybackEcho)
            {
                echoFilter.wetMix = playbackEchoWetMix;
                echoFilter.dryMix = 1f;
            }
        }
    }

    private void ApplyStopEffects()
    {
        if (!stopSettingsCaptured)
        {
            CaptureStopSettings();
        }

        if (reverbFilter != null)
        {
            // Let the reverb zone supply the tail when zone reverb is enabled.
            reverbFilter.enabled = !reactToReverbZones;

            if (reverbFilter.enabled)
            {
                reverbFilter.dryLevel = stopReverbDryLevel;
                reverbFilter.reverbLevel = stopReverbLevel;
            }
        }

        if (echoFilter != null)
        {
            echoFilter.enabled = true;
            echoFilter.wetMix = stopEchoWetMix;
            echoFilter.dryMix = stopEchoDryMix;
        }
    }

    private void ApplyReverbZoneMode()
    {
        if (audioSource == null) return;

        // Reverb zones affect 2D and 3D sources alike; the source just needs to be
        // allowed to receive them. The fixed AudioReverbFilter is disabled separately
        // in ApplyPlaybackEffects/ApplyStopEffects so it cannot mask the zone reverb.
        audioSource.bypassReverbZones = !reactToReverbZones;
    }

    private int GetRandomClipIndex()
    {
        if (audioClips.Length <= 1)
        {
            return 0;
        }

        if (useShuffleSystem)
        {
            return GetShuffledIndex();
        }
        else if (avoidRepeat && lastPlayedIndex != -1)
        {
            int randomIndex;
            do
            {
                randomIndex = Random.Range(0, audioClips.Length);
            } while (randomIndex == lastPlayedIndex);

            return randomIndex;
        }
        else
        {
            return Random.Range(0, audioClips.Length);
        }
    }

    private int GetShuffledIndex()
    {
        if (availableIndices.Count == 0)
        {
            ResetShuffleSystem();
        }

        int selectedIndex = availableIndices[0];
        availableIndices.RemoveAt(0);
        playedIndices.Add(selectedIndex);

        return selectedIndex;
    }

    private void ResetShuffleSystem()
    {
        availableIndices.Clear();
        availableIndices.AddRange(playedIndices);
        playedIndices.Clear();

        ShuffleList(availableIndices);
    }

    private void ShuffleList(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            int temp = list[i];
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }

    public void ResetShuffle()
    {
        InitializeShuffleSystem();
        Debug.Log("Shuffle system reset");
    }

    public bool IsPlaying()
    {
        return audioSource != null && audioSource.isPlaying;
    }

    public bool ReactToReverbZones
    {
        get { return reactToReverbZones; }
        set
        {
            if (reactToReverbZones == value) return;

            reactToReverbZones = value;
            ApplyReverbZoneMode();
            ApplyPlaybackEffects();
        }
    }
}
