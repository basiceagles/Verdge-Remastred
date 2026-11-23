using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum AntiAliasingType
{
    None = 0,
    FXAA = 1,
    SMAA = 2,
    TAA = 3
}

public class Settings : MonoBehaviour
{
    private static Settings s_Instance;
    private bool isSettingsOpenEnabled = true;

    public static Settings Instance => s_Instance;

    public static bool IsSettingsOpenEnabled => Instance != null && Instance.isSettingsOpenEnabled;

    public static void SetSettingsOpenEnabled(bool enabled)
    {
        if (Instance == null)
        {
            Debug.LogWarning("Settings instance not ready yet");
            return;
        }

        Instance.isSettingsOpenEnabled = enabled;
    }

    #region Public References

    [Header("Input")]
    public InputActionAsset inputActions;
    private InputAction m_MenuOpen;

    [Header("UI References")]
    public GameObject settingsUI;
    public GameObject mainMenuUI;
    public GameObject blackScreenBackground;
    public TMPro.TMP_Dropdown resolutionDropdown;
    public TMPro.TMP_Dropdown refreshRateDropdown;
    public Toggle fullscreenToggle;
    public Toggle vsyncToggle;
    public Toggle shadowsToggle;
    public Toggle toggleShakeCamera;
    public Toggle toggleCameraSpeedZoom;
    public Toggle toggleCameraTilt;
    public Toggle toggleSubtitles;
    public Toggle fpsCounterToggle;
    public GameObject fpsCounterLabel;
    public Toggle speedTextToggle;
    public TMPro.TMP_Dropdown languageDropdown;
    public TMPro.TMP_Dropdown antiAliasingDropdown;
    public Slider brightnessSlider;
    public Slider sensitivitySlider;

    [Header("Pause Menu")]
    public GameObject pauseMenu;
    public Button resumeButton;
    public Button settingsButton;
    public Button quitToMenuButton;
    public string menuSceneName = "MainMenu";

    [Header("Settings Menu")]
    public Button saveAndCloseButton;

    [Header("Main Menu")]
    public Button settingsOpenButton;

    [Header("Quit Confirmation")]
    public GameObject confirmPanel;
    public Button confirmYesButton;
    public Button confirmNoButton;

    [Header("Settings Tabs")]
    public Button audioTabButton;
    public Button videoTabButton;
    public Button otherTabButton;
    public Button controlsTabButton;

    [Header("Settings Tab Pages")]
    public GameObject audioPage;
    public GameObject videoPage;
    public GameObject otherPage;
    public GameObject controlsPage;
    private int currentSettingsPage = 1;

    [Header("Settings")]
    public bool isMainMenu;
    public Volume postProcessVolume;
    // TEMPORARILY DISABLED: public CameraController cameraController;
    // TEMPORARILY DISABLED: public CameraShake camShake;
    // TEMPORARILY DISABLED: public SpeedFOVEffect speedFovEffect;
    public Camera mainCamera;
    public PlayerController playerController;
    public KeyRebindManager keyRebindManager;

    [Header("Other References")]
    // TEMPORARILY DISABLED: [SerializeField] private PerkSelectorScript perkSelectorScript;

    #endregion

    #region Private References

    [Header("Audio Mixer Settings")]
    [SerializeField] private AudioMixerGroup masterMixerGroup;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioMixerGroup musicMixerGroup;
    [SerializeField] private AudioMixerGroup uiMixerGroup;
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider uiSlider;

    [Header("Other Settings")]
    private GameObject fpsCounterTarget;
    private TMPro.TMP_Text speedTextTarget;
    private TMPro.TMP_Text speedTextUITarget;
    private UniversalAdditionalCameraData cameraData;

    #endregion

    #region Runtime State

    private Resolution[] resolutions;
    private List<string> uniqueResolutions = new List<string>();
    private List<int> availableRefreshRates = new List<int>();
    private int targetFPS = -1;
    private int lastDisplayCount = 0;
    private int lastMonitorRefreshRate = 0;
    private float nextDisplayCheckTime;
    private bool mainMenuIsActive = false;
    private bool settingsIsActive = false;
    private float timeScaleBeforePause = 1f;
    private AudioSource[] allAudioSourcesInScene;

    public bool IsPaused => mainMenuIsActive || settingsIsActive;

    #endregion

    #region Lifecycle

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(s_Instance.gameObject);
        }

        s_Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (isMainMenu)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (playerController == null)
            {
                playerController = UnityEngine.Object.FindFirstObjectByType<PlayerController>();

                if (playerController == null)
                    Debug.LogWarning($"[Settings] No PlayerController found in scene.");
            }
        }

        ResolveFpsCounterTarget();

        if (fpsCounterTarget == null)
        {
            Debug.LogWarning("Settings: FpsCounterUI not found in the scene.");
        }

        ResolveSpeedTextTarget();
        ResolveSpeedTextUITarget();

        if (speedTextTarget == null && !isMainMenu)
        {
            Debug.LogWarning("Settings: SpeedText not found in the scene.");
        }

        if (speedTextUITarget == null && !isMainMenu)
        {
            Debug.LogWarning("Settings: SpeedTextUI not found in the scene.");
        }

        if (mainCamera != null)
        {
            cameraData = mainCamera.GetUniversalAdditionalCameraData();
        }

        SetupResolutionDropdown();
        SetupRefreshRateDropdown();

        if (!PlayerPrefs.HasKey("FirstLaunch"))
        {
            Resolution currentRes = Screen.currentResolution;
            int maxRefreshRate = GetRefreshRateHertz(currentRes);

            foreach (Resolution res in resolutions)
            {
                if (res.width == currentRes.width && res.height == currentRes.height)
                {
                    int resRefreshRate = GetRefreshRateHertz(res);
                    if (resRefreshRate > maxRefreshRate)
                    {
                        maxRefreshRate = resRefreshRate;
                    }
                }
            }

            Screen.SetResolution(currentRes.width, currentRes.height, FullScreenMode.FullScreenWindow, RefreshRateFromHertz(maxRefreshRate));

            int optimalIndex = 0;
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (resolutions[i].width == currentRes.width &&
                    resolutions[i].height == currentRes.height &&
                    GetRefreshRateHertz(resolutions[i]) == maxRefreshRate)
                {
                    optimalIndex = i;
                    break;
                }
            }

            PlayerPrefs.SetInt("FirstLaunch", 1);
            PlayerPrefs.SetInt("Fullscreen", 1);
            PlayerPrefs.SetInt("ResolutionIndex", optimalIndex);
            PlayerPrefs.Save();
        }

        RealTimeLoad();
        SetupAntiAliasingDropdown();
        SetupLanguageDropdown();
        LoadSettings();

        if (keyRebindManager != null)
            keyRebindManager.LoadBindings();

        FindAllAudioSourcesInScene();

        if (inputActions != null)
        {
            m_MenuOpen = inputActions.FindAction("MenuOpen");
        }
        else
        {
            m_MenuOpen = InputSystem.actions != null ? InputSystem.actions.FindAction("MenuOpen") : null;
        }

        if (m_MenuOpen == null)
        {
            Debug.LogWarning("Settings: 'MenuOpen' input action not found. Falling back to the Escape key.");
        }

        lastDisplayCount = Display.displays.Length;
        lastMonitorRefreshRate = GetRefreshRateHertz(Screen.currentResolution);

        Time.timeScale = 1f;
        UnPauseAllAudioSource();

        SetupMenuUI();

        if (pauseMenu != null) pauseMenu.SetActive(false);
        if (settingsUI != null) settingsUI.SetActive(false);
        if (confirmPanel != null) confirmPanel.SetActive(false);
        if (blackScreenBackground != null) blackScreenBackground.SetActive(false);
        if (audioPage != null) audioPage.SetActive(false);
        if (videoPage != null) videoPage.SetActive(false);
        if (otherPage != null) otherPage.SetActive(false);
        if (controlsPage != null) controlsPage.SetActive(false);

        ValidateReferences();
    }

    private void Update()
    {
        if (!IsSettingsOpenEnabled) return;

        // TEMPORARILY DISABLED: PerkSelectorScript is currently unavailable.
        // bool isPerkMenuOpen = perkSelectorScript != null && perkSelectorScript.isPerkMenuOpen;
        bool isPerkMenuOpen = false;

        bool isPausePressed = false;
        if (m_MenuOpen != null)
        {
            isPausePressed = m_MenuOpen.WasPressedThisFrame();
        }
        else if (Keyboard.current != null)
        {
            isPausePressed = Keyboard.current.escapeKey.wasPressedThisFrame;
        }

        if (isPausePressed && !isMainMenu && !isPerkMenuOpen)
        {
            if (confirmPanel != null && confirmPanel.activeSelf)
            {
                HideQuitConfirm();
            }
            else if (!mainMenuIsActive && !settingsIsActive)
            {
                FindAllAudioSourcesInScene();
                OpenPauseMenu();
            }
            else if (!settingsIsActive)
            {
                ResumeGame();
            }
        }

        if (Time.unscaledTime >= nextDisplayCheckTime)
        {
            nextDisplayCheckTime = Time.unscaledTime + 1f;
            CheckForDisplayChanges();

            // Settings persists via DontDestroyOnLoad, so re-resolve the
            // scene-local speed labels and re-apply the saved state.
            ResolveSpeedTextTarget();
            ResolveSpeedTextUITarget();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Keyboard.current != null && Keyboard.current.deleteKey.wasPressedThisFrame)
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        if (Keyboard.current != null && Keyboard.current.numpad3Key.wasPressedThisFrame)
        {
            DialogueProgress.ResetFlags();
        }

        // ВРЕМЕННО: reset уровня на кнопку R
        if (!isMainMenu && !mainMenuIsActive && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
#endif
    }

    private void LateUpdate()
    {
        if (targetFPS > 0 && QualitySettings.vSyncCount == 0)
        {
            float targetFrameTime = 1f / targetFPS;
            float currentFrameTime = Time.unscaledDeltaTime;

            if (currentFrameTime < targetFrameTime)
            {
                int sleepTime = (int)((targetFrameTime - currentFrameTime) * 1000f);
                if (sleepTime > 0)
                {
                    System.Threading.Thread.Sleep(sleepTime);
                }
            }
        }
    }

    #endregion

    #region Reference Validation

    private void ValidateReferences()
    {
        // TEMPORARILY DISABLED: project-specific script references.
        // ValidateReference("CameraController", cameraController);
        // ValidateReference("CameraShake", camShake);
        // ValidateReference("SpeedFOVEffect", speedFovEffect);
        ValidateReference("KeyRebindManager", keyRebindManager);
        ValidateReference("Camera", mainCamera);
        // ValidateReference("PlayerController", playerController);
        // ValidateReference("PerkSelectorScript", perkSelectorScript);
        ValidateReference("PostProcess Volume", postProcessVolume);
        ValidateReference("Master AudioMixerGroup", masterMixerGroup);
        ValidateReference("SFX AudioMixerGroup", sfxMixerGroup);
        ValidateReference("Music AudioMixerGroup", musicMixerGroup);
        ValidateReference("UI AudioMixerGroup", uiMixerGroup);
        ValidateReference("Pause Menu", pauseMenu);
        ValidateReference("Resume Button", resumeButton);
        ValidateReference("Settings Button", settingsButton);
        ValidateReference("Quit To Menu Button", quitToMenuButton);
        ValidateReference("Save And Close Button", saveAndCloseButton);
        ValidateReference("Audio Tab Button", audioTabButton);
        ValidateReference("Video Tab Button", videoTabButton);
        ValidateReference("Other Tab Button", otherTabButton);
        ValidateReference("Controls Tab Button", controlsTabButton);
        ValidateReference("Audio Page", audioPage);
        ValidateReference("Video Page", videoPage);
        ValidateReference("Other Page", otherPage);
        ValidateReference("Controls Page", controlsPage);
    }

    private void ValidateReference(string scriptName, UnityEngine.Object reference)
    {
        if (reference == null)
        {
            Debug.LogWarning("Settings: " + scriptName + " script not found. Check that it is assigned in the Inspector.");
        }
    }

    #endregion

    #region Setup

    private void SetupResolutionDropdown()
    {
        resolutions = Screen.resolutions;
        if (resolutionDropdown != null) resolutionDropdown.ClearOptions();
        uniqueResolutions.Clear();

        int currentResolutionIndex = 0;

        for (int i = 0; i < resolutions.Length; i++)
        {
            string resolutionString = resolutions[i].width + "x" + resolutions[i].height;

            if (!uniqueResolutions.Contains(resolutionString))
            {
                uniqueResolutions.Add(resolutionString);
            }

            if (resolutions[i].width == Screen.currentResolution.width &&
                resolutions[i].height == Screen.currentResolution.height)
            {
                currentResolutionIndex = uniqueResolutions.IndexOf(resolutionString);
            }
        }

        if (resolutionDropdown != null)
        {
            resolutionDropdown.AddOptions(uniqueResolutions);
            resolutionDropdown.value = currentResolutionIndex;
            resolutionDropdown.RefreshShownValue();
        }
    }

    private void SetupRefreshRateDropdown()
    {
        UpdateAvailableRefreshRates();

        int currentRefreshRateIndex = 1;
        for (int i = 0; i < availableRefreshRates.Count; i++)
        {
            if (availableRefreshRates[i] == GetRefreshRateHertz(Screen.currentResolution))
            {
                currentRefreshRateIndex = i;
                break;
            }
        }

        if (refreshRateDropdown != null)
        {
            refreshRateDropdown.value = currentRefreshRateIndex;
            refreshRateDropdown.RefreshShownValue();
        }
    }

    private void UpdateAvailableRefreshRates()
    {
        availableRefreshRates.Clear();
        if (refreshRateDropdown != null) refreshRateDropdown.ClearOptions();

        if (resolutionDropdown == null || uniqueResolutions.Count == 0)
        {
            availableRefreshRates.Add(0);
            return;
        }

        string currentResolutionString = uniqueResolutions[resolutionDropdown.value];
        string[] parts = currentResolutionString.Split('x');
        int width = int.Parse(parts[0]);
        int height = int.Parse(parts[1]);

        List<string> refreshRateOptions = new List<string>();

        availableRefreshRates.Add(0);
        refreshRateOptions.Add("No limits");

        for (int i = 0; i < resolutions.Length; i++)
        {
            if (resolutions[i].width == width && resolutions[i].height == height)
            {
                int resRefreshRate = GetRefreshRateHertz(resolutions[i]);
                if (!availableRefreshRates.Contains(resRefreshRate))
                {
                    availableRefreshRates.Add(resRefreshRate);
                    refreshRateOptions.Add(resRefreshRate + "Hz");
                }
            }
        }

        if (refreshRateDropdown != null) refreshRateDropdown.AddOptions(refreshRateOptions);
    }

    private void SetupAntiAliasingDropdown()
    {
        if (antiAliasingDropdown == null) return;

        antiAliasingDropdown.ClearOptions();
        List<string> antiAliasingOptions = new List<string>
        {
            "None",
            "FXAA",
            "SMAA",
            "TAA"
        };
        antiAliasingDropdown.AddOptions(antiAliasingOptions);
    }

    private void SetupLanguageDropdown()
    {
        if (languageDropdown == null) return;

        languageDropdown.ClearOptions();
        List<string> languageOptions = new List<string>
        {
            "English",
            "Русский"
        };
        languageDropdown.AddOptions(languageOptions);
    }

    private void LoadSettings()
    {
        LoadDropdownValue("ResolutionIndex", resolutionDropdown, uniqueResolutions.Count);
        LoadDropdownValue("RefreshRateIndex", refreshRateDropdown, availableRefreshRates.Count);

        int antiAliasingType = PlayerPrefs.GetInt("AntiAliasing", 1);
        if (antiAliasingDropdown != null) antiAliasingDropdown.SetValueWithoutNotify(antiAliasingType);
        SetAntiAliasing(antiAliasingType);

        bool isFullscreen = PlayerPrefs.GetInt("Fullscreen", 1) == 1;
        if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(isFullscreen);
        SetFullscreen(isFullscreen);

        bool shadowsEnabled = PlayerPrefs.GetInt("Shadows", 1) == 1;
        if (shadowsToggle != null) shadowsToggle.SetIsOnWithoutNotify(shadowsEnabled);
        SetShadows(shadowsEnabled);

        bool vsyncEnabled = PlayerPrefs.GetInt("VSync", 0) == 1;
        if (vsyncToggle != null) vsyncToggle.SetIsOnWithoutNotify(vsyncEnabled);
        SetVSync(vsyncEnabled);

        float brightness = PlayerPrefs.GetFloat("Brightness", 1f);
        if (brightnessSlider != null) brightnessSlider.SetValueWithoutNotify(brightness);
        SetBrightness(brightness);

        float sensitivity = PlayerPrefs.GetFloat("Sensitivity", 5f);
        if (sensitivitySlider != null)
        {
            sensitivitySlider.minValue = 0f;
            sensitivitySlider.maxValue = 10f;
            sensitivitySlider.SetValueWithoutNotify(sensitivity);
        }
        SetSensitivity(sensitivity);

        float masterVolume = PlayerPrefs.GetFloat("MasterVolume", 0.8f);
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(masterVolume);
        MasterMixerVolume(masterVolume);

        float sfxVolume = PlayerPrefs.GetFloat("SfxVolume", 0.8f);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfxVolume);
        SfxMixerVolume(sfxVolume);

        float musicVolume = PlayerPrefs.GetFloat("MusicVolume", 0.8f);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(musicVolume);
        MusicMixerVolume(musicVolume);

        float uiVolume = PlayerPrefs.GetFloat("UiVolume", 0.8f);
        if (uiSlider != null) uiSlider.SetValueWithoutNotify(uiVolume);
        UiMixerVolume(uiVolume);

        bool fpsEnabled = PlayerPrefs.GetInt("FPSCounter", 0) == 1;
        if (fpsCounterToggle != null) fpsCounterToggle.SetIsOnWithoutNotify(fpsEnabled);
        SetFpsCounter(fpsEnabled);

        bool speedTextEnabled = PlayerPrefs.GetInt("SpeedText", 1) == 1;
        if (speedTextToggle != null) speedTextToggle.SetIsOnWithoutNotify(speedTextEnabled);
        SetSpeedText(speedTextEnabled);

        bool shakeEnabled = PlayerPrefs.GetInt("ShakeCamera", 1) == 1;
        if (toggleShakeCamera != null) toggleShakeCamera.SetIsOnWithoutNotify(shakeEnabled);
        SetCameraShake(shakeEnabled);

        bool speedZoomEnabled = PlayerPrefs.GetInt("CameraSpeedZoom", 1) == 1;
        if (toggleCameraSpeedZoom != null) toggleCameraSpeedZoom.SetIsOnWithoutNotify(speedZoomEnabled);
        SetCameraSpeedZoom(speedZoomEnabled);

        bool cameraTiltEnabled = PlayerPrefs.GetInt("CameraTilt", 1) == 1;
        if (toggleCameraTilt != null) toggleCameraTilt.SetIsOnWithoutNotify(cameraTiltEnabled);
        SetCameraTilt(cameraTiltEnabled);

        bool subtitlesEnabled = PlayerPrefs.GetInt("Subtitles", 1) == 1;
        if (toggleSubtitles != null) toggleSubtitles.SetIsOnWithoutNotify(subtitlesEnabled);
        SetSubtitles(subtitlesEnabled);

        int languageIndex = PlayerPrefs.GetInt("Language", 1);
        if (languageDropdown != null) languageDropdown.SetValueWithoutNotify(languageIndex);
        SetLanguage(languageIndex);
    }

    private void LoadDropdownValue(string key, TMPro.TMP_Dropdown dropdown, int maxCount)
    {
        if (dropdown == null) return;

        int savedValue = PlayerPrefs.GetInt(key, dropdown.value);

        if (savedValue >= 0 && savedValue < maxCount)
        {
            dropdown.value = savedValue;
        }
        else if (maxCount > 0)
        {
            Debug.LogWarning($"Settings: Saved value for '{key}' is invalid ({savedValue}). Using current dropdown value.");
        }
    }

    private void RealTimeLoad()
    {
        if (masterSlider != null) masterSlider.onValueChanged.AddListener(MasterMixerVolume);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(SfxMixerVolume);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(MusicMixerVolume);
        if (uiSlider != null) uiSlider.onValueChanged.AddListener(UiMixerVolume);
        if (brightnessSlider != null) brightnessSlider.onValueChanged.AddListener(SetBrightness);
        if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(SetSensitivity);

        if (antiAliasingDropdown != null) antiAliasingDropdown.onValueChanged.AddListener(SetAntiAliasing);

        if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(SetResolution);
        if (refreshRateDropdown != null) refreshRateDropdown.onValueChanged.AddListener(SetRefreshRate);

        if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        if (vsyncToggle != null) vsyncToggle.onValueChanged.AddListener(SetVSync);

        if (shadowsToggle != null) shadowsToggle.onValueChanged.AddListener(SetShadows);
        if (toggleShakeCamera != null) toggleShakeCamera.onValueChanged.AddListener(SetCameraShake);
        if (toggleCameraSpeedZoom != null) toggleCameraSpeedZoom.onValueChanged.AddListener(SetCameraSpeedZoom);
        if (toggleCameraTilt != null) toggleCameraTilt.onValueChanged.AddListener(SetCameraTilt);
        if (toggleSubtitles != null) toggleSubtitles.onValueChanged.AddListener(SetSubtitles);
        if (speedTextToggle != null) speedTextToggle.onValueChanged.AddListener(SetSpeedText);
        if (languageDropdown != null) languageDropdown.onValueChanged.AddListener(SetLanguage);
    }

    private void SetupMenuUI()
    {
        if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (quitToMenuButton != null) quitToMenuButton.onClick.AddListener(ShowQuitConfirm);
        if (saveAndCloseButton != null) saveAndCloseButton.onClick.AddListener(SaveAndClose);

        if (settingsOpenButton != null && isMainMenu)
        {
            settingsOpenButton.onClick.AddListener(OpenSettings);
        }

        if (confirmYesButton != null) confirmYesButton.onClick.AddListener(QuitToMenu);
        if (confirmNoButton != null) confirmNoButton.onClick.AddListener(HideQuitConfirm);

        if (audioTabButton != null) audioTabButton.onClick.AddListener(() => SetSettingsPage(0));
        if (videoTabButton != null) videoTabButton.onClick.AddListener(() => SetSettingsPage(1));
        if (otherTabButton != null) otherTabButton.onClick.AddListener(() => SetSettingsPage(2));
        if (controlsTabButton != null) controlsTabButton.onClick.AddListener(() => SetSettingsPage(3));
    }

    #endregion

    #region Audio

    private void FindAllAudioSourcesInScene()
    {
        allAudioSourcesInScene = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);

        if (allAudioSourcesInScene == null || allAudioSourcesInScene.Length == 0)
        {
            Debug.LogWarning("Settings: No AudioSource components found in the scene.");
        }
    }

    private void PauseAllAudioSource()
    {
        if (allAudioSourcesInScene == null) return;

        foreach (AudioSource audio in allAudioSourcesInScene)
        {
            audio.Pause();
        }
    }

    private void UnPauseAllAudioSource()
    {
        if (allAudioSourcesInScene == null) return;

        foreach (AudioSource audio in allAudioSourcesInScene)
        {
            audio.UnPause();
        }
    }

    public void MasterMixerVolume(float sliderValue)
    {
        PlayerPrefs.SetFloat("MasterVolume", sliderValue);

        if (masterMixerGroup == null || masterMixerGroup.audioMixer == null)
        {
            return;
        }

        float volumeDB = ConvertToDecibels(sliderValue);
        masterMixerGroup.audioMixer.SetFloat("Master", volumeDB);
    }

    public void SfxMixerVolume(float sliderValue)
    {
        PlayerPrefs.SetFloat("SfxVolume", sliderValue);

        if (sfxMixerGroup == null || sfxMixerGroup.audioMixer == null)
        {
            return;
        }

        float volumeDB = ConvertToDecibels(sliderValue);
        sfxMixerGroup.audioMixer.SetFloat("SFX", volumeDB);
    }

    public void MusicMixerVolume(float sliderValue)
    {
        PlayerPrefs.SetFloat("MusicVolume", sliderValue);

        if (musicMixerGroup == null || musicMixerGroup.audioMixer == null)
        {
            return;
        }

        float volumeDB = ConvertToDecibels(sliderValue);
        musicMixerGroup.audioMixer.SetFloat("Music", volumeDB);
    }

    public void UiMixerVolume(float sliderValue)
    {
        PlayerPrefs.SetFloat("UiVolume", sliderValue);

        if (uiMixerGroup == null || uiMixerGroup.audioMixer == null)
        {
            return;
        }

        float volumeDB = ConvertToDecibels(sliderValue);
        uiMixerGroup.audioMixer.SetFloat("UIMusic", volumeDB);
    }

    private float ConvertToDecibels(float linearVolume)
    {
        if (linearVolume <= 0.001f)
            return -80f;

        float adjustedVolume = Mathf.Pow(linearVolume, 0.7f);
        return Mathf.Log10(adjustedVolume) * 20f;
    }

    #endregion

    #region UI Menu Controls

    private void SetBlackScreen(bool state)
    {
        if (isMainMenu || blackScreenBackground == null)
        {
            return;
        }

        blackScreenBackground.SetActive(state);
    }

    public void SaveAndClose()
    {
        if (resolutionDropdown != null) PlayerPrefs.SetInt("ResolutionIndex", resolutionDropdown.value);        if (refreshRateDropdown != null) PlayerPrefs.SetInt("RefreshRateIndex", refreshRateDropdown.value);
        PlayerPrefs.SetInt("Fullscreen", Screen.fullScreen ? 1 : 0);
        PlayerPrefs.SetInt("VSync", QualitySettings.vSyncCount);
        if (brightnessSlider != null) PlayerPrefs.SetFloat("Brightness", brightnessSlider.value);
        if (sensitivitySlider != null) PlayerPrefs.SetFloat("Sensitivity", sensitivitySlider.value);
        if (fpsCounterToggle != null) PlayerPrefs.SetInt("FPSCounter", fpsCounterToggle.isOn ? 1 : 0);
        if (antiAliasingDropdown != null) PlayerPrefs.SetInt("AntiAliasing", antiAliasingDropdown.value);
        if (shadowsToggle != null) PlayerPrefs.SetInt("Shadows", shadowsToggle.isOn ? 1 : 0);
        if (toggleShakeCamera != null) PlayerPrefs.SetInt("ShakeCamera", toggleShakeCamera.isOn ? 1 : 0);
        if (toggleCameraSpeedZoom != null) PlayerPrefs.SetInt("CameraSpeedZoom", toggleCameraSpeedZoom.isOn ? 1 : 0);
        if (toggleCameraTilt != null) PlayerPrefs.SetInt("CameraTilt", toggleCameraTilt.isOn ? 1 : 0);
        if (toggleSubtitles != null) PlayerPrefs.SetInt("Subtitles", toggleSubtitles.isOn ? 1 : 0);
        if (speedTextToggle != null) PlayerPrefs.SetInt("SpeedText", speedTextToggle.isOn ? 1 : 0);
        if (languageDropdown != null) PlayerPrefs.SetInt("Language", languageDropdown.value);

        PlayerPrefs.Save();

        if (settingsUI != null)
        {
            settingsUI.SetActive(false);
        }

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        SetBlackScreen(false);

        mainMenuIsActive = false;
        settingsIsActive = false;

        if (!isMainMenu)
        {
            Time.timeScale = timeScaleBeforePause;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            UnPauseAllAudioSource();

            if (playerController != null)
                playerController.SetCameraMovementEnabled(true);
        }

        bool isFpsCounterOn = fpsCounterToggle != null && fpsCounterToggle.isOn;
        SetFpsCounter(isFpsCounterOn);

        bool isSpeedTextOn = speedTextToggle != null && speedTextToggle.isOn;
        SetSpeedText(isSpeedTextOn);
    }

    private void ShowQuitConfirm()
    {
        if (confirmPanel != null)
        {
            confirmPanel.SetActive(true);
        }

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetBlackScreen(true);
    }

    private void HideQuitConfirm()
    {
        if (confirmPanel != null)
        {
            confirmPanel.SetActive(false);
        }

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(true);
        }
    }

    public void QuitToMenu()
    {
        if (string.IsNullOrWhiteSpace(menuSceneName))
        {
            Debug.LogWarning("Settings: No menu scene name assigned. Cannot quit to menu.");
            return;
        }

        Time.timeScale = 1f;
        UnPauseAllAudioSource();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        LoadingSceneData.SceneToLoad = menuSceneName;
        SceneManager.LoadScene("LoadingScreen");
    }

    public void OpenMainMenuSettings()
    {
        if (!isSettingsOpenEnabled)
            return;

        if (mainMenuUI != null)
        {
            mainMenuUI.SetActive(true);
        }

        mainMenuIsActive = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (!isMainMenu)
        {
            timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;

            PauseAllAudioSource();

            if (playerController != null)
                playerController.SetCameraMovementEnabled(false);
        }
    }

    public void OpenPauseMenu()
    {
        if (!isSettingsOpenEnabled || isMainMenu)
            return;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(true);
        }

        SetBlackScreen(true);

        mainMenuIsActive = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        timeScaleBeforePause = Time.timeScale;
        Time.timeScale = 0f;

        PauseAllAudioSource();

        if (playerController != null)
            playerController.SetCameraMovementEnabled(false);
    }

    public void ResumeGame()
    {
        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        if (settingsUI != null)
        {
            settingsUI.SetActive(false);
        }

        SetBlackScreen(false);

        mainMenuIsActive = false;
        settingsIsActive = false;

        if (!isMainMenu)
        {
            Time.timeScale = timeScaleBeforePause;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            UnPauseAllAudioSource();

            if (playerController != null)
                playerController.SetCameraMovementEnabled(true);
        }
    }

    public void OpenSettings()
    {
        if (!isSettingsOpenEnabled)
            return;

        if (isMainMenu)
        {
            if (settingsUI != null)
            {
                settingsUI.SetActive(true);
            }

            settingsIsActive = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SetSettingsPage(currentSettingsPage);
            return;
        }

        //timeScaleBeforePause = Time.timeScale; //УДОЛИ НАХУЙ!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
        Time.timeScale = 0f;

        if (playerController != null)
            playerController.SetCameraMovementEnabled(false);

        if (settingsUI != null)
        {
            settingsUI.SetActive(true);
        }

        if (mainMenuUI != null)
        {
            mainMenuUI.SetActive(false);
        }

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        SetBlackScreen(true);

        settingsIsActive = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetSettingsPage(currentSettingsPage);
    }

    public void CloseMainMenuSettings()
    {
        if (!isMainMenu)
        {
            Time.timeScale = timeScaleBeforePause;

            UnPauseAllAudioSource();

            if (playerController != null)
                playerController.SetCameraMovementEnabled(true);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (mainMenuUI != null)
            {
                mainMenuUI.SetActive(false);
            }

            SetBlackScreen(false);

            mainMenuIsActive = false;
        }
    }

    public void ResetKeybinds()
    {
        if (keyRebindManager != null)
        {
            keyRebindManager.ResetToDefaults();
        }
    }

    public void SetSettingsPage(int pageIndex)
    {
        currentSettingsPage = pageIndex;
        if (audioPage != null) audioPage.SetActive(pageIndex == 0);
        if (videoPage != null) videoPage.SetActive(pageIndex == 1);
        if (otherPage != null) otherPage.SetActive(pageIndex == 2);
        if (controlsPage != null) controlsPage.SetActive(pageIndex == 3);

        SelectSettingsTab(pageIndex);
    }

    private void SelectSettingsTab(int pageIndex)
    {
        Button tabButton = null;

        switch (pageIndex)
        {
            case 0: tabButton = audioTabButton; break;
            case 1: tabButton = videoTabButton; break;
            case 2: tabButton = otherTabButton; break;
            case 3: tabButton = controlsTabButton; break;
        }

        if (tabButton != null)
        {
            tabButton.Select();
        }
    }

    #endregion

    #region Display Settings

    private void CheckForDisplayChanges()
    {
        int currentMonitorRefreshRate = GetRefreshRateHertz(Screen.currentResolution);

        if (Display.displays.Length != lastDisplayCount || currentMonitorRefreshRate != lastMonitorRefreshRate)
        {
            lastDisplayCount = Display.displays.Length;
            lastMonitorRefreshRate = currentMonitorRefreshRate;

            SetupResolutionDropdown();
            SetupRefreshRateDropdown();

            if (QualitySettings.vSyncCount == 0)
            {
                ApplyCurrentSettings();
            }
        }
    }

    public void SetResolution(int resolutionIndex)
    {
        UpdateAvailableRefreshRates();
        ApplyCurrentSettings();
    }

    public void SetRefreshRate(int refreshRateIndex)
    {
        ApplyCurrentSettings();
    }

    private void ApplyCurrentSettings()
    {
        if (resolutionDropdown == null || refreshRateDropdown == null)
        {
            Debug.LogWarning("Settings: Cannot apply display settings because the resolution or refresh-rate dropdowns are not assigned.");
            return;
        }

        if (uniqueResolutions.Count == 0 || availableRefreshRates.Count == 0)
        {
            Debug.LogWarning("Settings: Cannot apply display settings because no valid resolutions or refresh rates were found.");
            return;
        }

        if (resolutionDropdown.value < 0 || resolutionDropdown.value >= uniqueResolutions.Count)
        {
            Debug.LogWarning($"Settings: Resolution dropdown index is invalid ({resolutionDropdown.value}).");
            return;
        }

        if (refreshRateDropdown.value < 0 || refreshRateDropdown.value >= availableRefreshRates.Count)
        {
            Debug.LogWarning($"Settings: Refresh-rate dropdown index is invalid ({refreshRateDropdown.value}).");
            return;
        }

        string resolutionString = uniqueResolutions[resolutionDropdown.value];
        string[] parts = resolutionString.Split('x');
        int width = int.Parse(parts[0]);
        int height = int.Parse(parts[1]);
        int refreshRate = availableRefreshRates[refreshRateDropdown.value];

        int actualRefreshRate = refreshRate > 0 ? refreshRate : GetRefreshRateHertz(Screen.currentResolution);

        if (!IsResolutionSupported(width, height, actualRefreshRate))
        {
            actualRefreshRate = GetNearestSupportedRefreshRate(width, height, actualRefreshRate);
        }

        Screen.SetResolution(width, height, Screen.fullScreenMode, RefreshRateFromHertz(actualRefreshRate));

        if (QualitySettings.vSyncCount == 0)
        {
            if (refreshRate == 0)
            {
                targetFPS = -1;
                Application.targetFrameRate = -1;
            }
            else
            {
                targetFPS = refreshRate;
                Application.targetFrameRate = targetFPS;
            }
        }
    }

    private static int GetRefreshRateHertz(Resolution resolution)
    {
        return Mathf.RoundToInt((float)resolution.refreshRateRatio.value);
    }

    private static RefreshRate RefreshRateFromHertz(int hertz)
    {
        return new RefreshRate { numerator = (uint)hertz, denominator = 1u };
    }

    private bool IsResolutionSupported(int width, int height, int refreshRate)
    {
        foreach (Resolution res in Screen.resolutions)
        {
            if (res.width == width && res.height == height && GetRefreshRateHertz(res) == refreshRate)
            {
                return true;
            }
        }
        return false;
    }

    private int GetNearestSupportedRefreshRate(int width, int height, int targetRefreshRate)
    {
        int nearestRate = 60;
        int minDifference = int.MaxValue;

        foreach (Resolution res in Screen.resolutions)
        {
            if (res.width == width && res.height == height)
            {
                int resRefreshRate = GetRefreshRateHertz(res);
                int difference = Mathf.Abs(resRefreshRate - targetRefreshRate);
                if (difference < minDifference)
                {
                    minDifference = difference;
                    nearestRate = resRefreshRate;
                }
            }
        }

        return nearestRate;
    }

    #endregion

    #region Gameplay Settings

    public void SetAntiAliasing(int antiAliasingIndex)
    {
        AntiAliasingType aaType = (AntiAliasingType)antiAliasingIndex;

        if (cameraData != null)
        {
            switch (aaType)
            {
                case AntiAliasingType.None:
                    cameraData.antialiasing = AntialiasingMode.None;
                    break;
                case AntiAliasingType.FXAA:
                    cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                    break;
                case AntiAliasingType.SMAA:
                    cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    cameraData.antialiasingQuality = AntialiasingQuality.High;
                    break;
                case AntiAliasingType.TAA:
                    cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                    break;
            }
        }

        PlayerPrefs.SetInt("AntiAliasing", antiAliasingIndex);
    }

    public void SetShadows(bool enabled)
    {
        if (cameraData != null)
        {
            cameraData.renderShadows = enabled;
        }

        PlayerPrefs.SetInt("Shadows", enabled ? 1 : 0);
    }

    public void SetFullscreen(bool isFullScreen)
    {
        FullScreenMode mode = isFullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

        Screen.fullScreenMode = mode;
        Screen.fullScreen = isFullScreen;
        Screen.SetResolution(Screen.width, Screen.height, mode);
    }

    public void SetVSync(bool enabled)
    {
        if (enabled)
        {
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            targetFPS = -1;
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            int refreshRate = availableRefreshRates.Count > 0 && refreshRateDropdown != null ? availableRefreshRates[refreshRateDropdown.value] : GetRefreshRateHertz(Screen.currentResolution);

            if (refreshRate == 0)
            {
                targetFPS = -1;
                Application.targetFrameRate = -1;
            }
            else
            {
                targetFPS = refreshRate;
                Application.targetFrameRate = targetFPS;
            }
        }
    }

    public void SetBrightness(float brightness)
    {
        if (postProcessVolume != null)
        {
            postProcessVolume.weight = brightness;
        }
        else
        {
            RenderSettings.ambientIntensity = brightness;
        }
    }

    public void SetSensitivity(float sensitivity)
    {
        if (playerController != null)
            playerController.SetSensitivity(sensitivity);

        PlayerPrefs.SetFloat("Sensitivity", sensitivity);
    }

    public void SetFpsCounter(bool enabled)
    {
        ResolveFpsCounterTarget();

        if (fpsCounterTarget == null)
        {
            return;
        }

        fpsCounterTarget.SetActive(enabled);
    }

    public void SetSpeedText(bool enabled)
    {
        ResolveSpeedTextTarget();
        ResolveSpeedTextUITarget();

        if (speedTextTarget != null)
        {
            speedTextTarget.enabled = enabled;
        }

        if (speedTextUITarget != null)
        {
            speedTextUITarget.enabled = enabled;
        }

        PlayerPrefs.SetInt("SpeedText", enabled ? 1 : 0);
    }

    /// <summary>
    /// Resolves the speed HUD label to show/hide.
    ///
    /// Found by name because Settings persists across scenes
    /// (DontDestroyOnLoad) while each scene has its own SpeedText
    /// object. If the previous label was destroyed by a scene change,
    /// Unity reports it as null and the find picks up the new scene's
    /// label, re-applying the saved visibility state.
    /// </summary>
    private void ResolveSpeedTextTarget()
    {
        if (speedTextTarget != null) return;

        GameObject speedTextObject = GameObject.Find("SpeedText");
        if (speedTextObject == null) return;

        speedTextTarget = speedTextObject.GetComponent<TMPro.TMP_Text>();
        if (speedTextTarget == null) return;

        // Freshly resolved label (first load or scene change): re-apply saved state.
        speedTextTarget.enabled = PlayerPrefs.GetInt("SpeedText", 1) == 1;
    }

    /// <summary>
    /// Resolves the readable speed HUD label ("14 units") to show/hide.
    ///
    /// Found by name because Settings persists across scenes
    /// (DontDestroyOnLoad) while each scene has its own SpeedTextUI
    /// object. If the previous label was destroyed by a scene change,
    /// Unity reports it as null and the find picks up the new scene's
    /// label, re-applying the saved visibility state.
    /// </summary>
    private void ResolveSpeedTextUITarget()
    {
        if (speedTextUITarget != null) return;

        GameObject speedTextUIObject = GameObject.Find("SpeedTextUI");
        if (speedTextUIObject == null) return;

        speedTextUITarget = speedTextUIObject.GetComponent<TMPro.TMP_Text>();
        if (speedTextUITarget == null) return;

        // Freshly resolved label (first load or scene change): re-apply saved state.
        speedTextUITarget.enabled = PlayerPrefs.GetInt("SpeedText", 1) == 1;
    }

    /// <summary>
    /// Resolves the FPS counter label to hide/show.
    ///
    /// Prefers the explicitly assigned fpsCounterLabel. Falls back to
    /// GameObject.Find("FpsCounterUI") because Settings persists across
    /// scenes (DontDestroyOnLoad) while each scene has its own
    /// FpsCounterUI object. If the assigned label was destroyed by a
    /// scene change, Unity reports it as null and the find fallback
    /// picks up the new scene's label.
    /// </summary>
    private void ResolveFpsCounterTarget()
    {
        if (fpsCounterLabel != null)
        {
            fpsCounterTarget = fpsCounterLabel;
            return;
        }

        fpsCounterTarget = GameObject.Find("FpsCounterUI");
    }

    public void SetCameraShake(bool enabled)
    {
        // TEMPORARILY DISABLED: CameraShake is currently unavailable.
        // if (camShake != null)
        // {
        //     camShake.enabled = enabled;
        // }
    }

    public void SetCameraSpeedZoom(bool enabled)
    {
        // TEMPORARILY DISABLED: SpeedFOVEffect is currently unavailable.
        // if (speedFovEffect != null)
        // {
        //     speedFovEffect.shrinkMultiplier = enabled ? 3.5f : 0f;
        // }

        PlayerPrefs.SetInt("CameraSpeedZoom", enabled ? 1 : 0);
    }

    public void SetCameraTilt(bool enabled)
    {
        // TEMPORARILY DISABLED: if (cameraController != null)
        {
            // TEMPORARILY DISABLED: cameraController.tiltAmount = enabled ? 10f : 0f;
        }

        PlayerPrefs.SetInt("CameraTilt", enabled ? 1 : 0);
    }

    public void SetSubtitles(bool enabled)
    {
        SubtitlesSystem.SubtitlesEnabled = enabled;
        PlayerPrefs.SetInt("Subtitles", enabled ? 1 : 0);
    }

    public void SetLanguage(int languageIndex)
    {
        PlayerPrefs.SetInt("Language", languageIndex);

        var locales = LocalizationSettings.AvailableLocales.Locales;
        if (locales.Count > languageIndex)
        {
            LocalizationSettings.SelectedLocale = locales[languageIndex];
        }
    }

    #endregion
}