using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class SettingsPreloader : MonoBehaviour
{
    [Header("Audio Mixer Groups")]
    [SerializeField] private AudioMixerGroup masterMixerGroup;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioMixerGroup musicMixerGroup;
    [SerializeField] private AudioMixerGroup uiMixerGroup;

    [Header("Optional References (auto-found if empty)")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Volume postProcessVolume;

    private UniversalAdditionalCameraData cameraData;

    private void Start()
    {
        ApplyAllSettings();
    }

    private void ApplyAllSettings()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null) cameraData = mainCamera.GetUniversalAdditionalCameraData();
        if (postProcessVolume == null) postProcessVolume = Object.FindFirstObjectByType<Volume>();

        ApplyVolumes();
        ApplyDisplay();
        ApplyQuality();
        ApplyMisc();
    }

    private void ApplyVolumes()
    {
        SetMixerFloat(masterMixerGroup, "Master", PlayerPrefs.GetFloat("MasterVolume", 0.8f));
        SetMixerFloat(sfxMixerGroup, "SFX", PlayerPrefs.GetFloat("SfxVolume", 0.8f));
        SetMixerFloat(musicMixerGroup, "Music", PlayerPrefs.GetFloat("MusicVolume", 0.8f));
        SetMixerFloat(uiMixerGroup, "UIMusic", PlayerPrefs.GetFloat("UiVolume", 0.8f));
    }

    private void ApplyDisplay()
    {
        bool isFullscreen = PlayerPrefs.GetInt("Fullscreen", 1) == 1;
        Screen.fullScreenMode = isFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.fullScreen = isFullscreen;

        bool vsyncEnabled = PlayerPrefs.GetInt("VSync", 0) == 1;
        QualitySettings.vSyncCount = vsyncEnabled ? 1 : 0;

        if (vsyncEnabled)
        {
            Application.targetFrameRate = -1;
        }
        else
        {
            ApplySavedResolution();
        }
    }

    private void ApplySavedResolution()
    {
        Resolution[] resolutions = Screen.resolutions;
        if (resolutions == null || resolutions.Length == 0) return;

        List<string> uniqueResolutions = new List<string>();
        for (int i = 0; i < resolutions.Length; i++)
        {
            string resolutionString = resolutions[i].width + "x" + resolutions[i].height;
            if (!uniqueResolutions.Contains(resolutionString))
            {
                uniqueResolutions.Add(resolutionString);
            }
        }

        if (uniqueResolutions.Count == 0) return;

        int resolutionIndex = PlayerPrefs.GetInt("ResolutionIndex", 0);
        if (resolutionIndex < 0 || resolutionIndex >= uniqueResolutions.Count) return;

        string[] parts = uniqueResolutions[resolutionIndex].Split('x');
        int width = int.Parse(parts[0]);
        int height = int.Parse(parts[1]);

        List<int> refreshRates = new List<int> { 0 };
        for (int i = 0; i < resolutions.Length; i++)
        {
            if (resolutions[i].width == width && resolutions[i].height == height)
            {
                int hertz = GetRefreshRateHertz(resolutions[i]);
                if (!refreshRates.Contains(hertz))
                {
                    refreshRates.Add(hertz);
                }
            }
        }

        int refreshRateIndex = PlayerPrefs.GetInt("RefreshRateIndex", 0);
        int refreshRate = refreshRateIndex >= 0 && refreshRateIndex < refreshRates.Count
            ? refreshRates[refreshRateIndex]
            : 0;

        if (refreshRate == 0)
        {
            Application.targetFrameRate = -1;
            Screen.SetResolution(width, height, Screen.fullScreenMode);
        }
        else
        {
            Application.targetFrameRate = refreshRate;
            Screen.SetResolution(width, height, Screen.fullScreenMode, RefreshRateFromHertz(refreshRate));
        }
    }

    private void ApplyQuality()
    {
        int antiAliasingIndex = PlayerPrefs.GetInt("AntiAliasing", 1);
        if (cameraData != null)
        {
            switch ((AntiAliasingType)antiAliasingIndex)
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

        bool shadowsEnabled = PlayerPrefs.GetInt("Shadows", 1) == 1;
        if (cameraData != null)
        {
            cameraData.renderShadows = shadowsEnabled;
        }

        float brightness = PlayerPrefs.GetFloat("Brightness", 1f);
        if (postProcessVolume != null)
        {
            postProcessVolume.weight = brightness;
        }
        else
        {
            RenderSettings.ambientIntensity = brightness;
        }
    }

    private void ApplyMisc()
    {
        bool fpsEnabled = PlayerPrefs.GetInt("FPSCounter", 0) == 1;
        GameObject fpsCounterTarget = GameObject.Find("FpsCounterUI");
        if (fpsCounterTarget != null)
        {
            fpsCounterTarget.SetActive(fpsEnabled);
        }

        int languageIndex = PlayerPrefs.GetInt("Language", 1);
        var locales = LocalizationSettings.AvailableLocales.Locales;
        if (locales.Count > languageIndex)
        {
            LocalizationSettings.SelectedLocale = locales[languageIndex];
        }

        SubtitlesSystem.SubtitlesEnabled = PlayerPrefs.GetInt("Subtitles", 1) == 1;
    }

    private void SetMixerFloat(AudioMixerGroup mixerGroup, string parameterName, float sliderValue)
    {
        if (mixerGroup == null || mixerGroup.audioMixer == null) return;

        float volumeDB = ConvertToDecibels(sliderValue);
        mixerGroup.audioMixer.SetFloat(parameterName, volumeDB);
    }

    private static float ConvertToDecibels(float linearVolume)
    {
        if (linearVolume <= 0.001f)
            return -80f;

        float adjustedVolume = Mathf.Pow(linearVolume, 0.7f);
        return Mathf.Log10(adjustedVolume) * 20f;
    }

    private static int GetRefreshRateHertz(Resolution resolution)
    {
        return Mathf.RoundToInt((float)resolution.refreshRateRatio.value);
    }

    private static RefreshRate RefreshRateFromHertz(int hertz)
    {
        return new RefreshRate { numerator = (uint)hertz, denominator = 1u };
    }
}
