using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ReverbZoneTrigger : MonoBehaviour
{
    [Header("Reverb")]
    [Tooltip("Premade Unity reverb preset to blend to while the player is inside this trigger.")]
    [SerializeField] private AudioReverbPreset reverbPreset = AudioReverbPreset.Underwater;

    [Tooltip("How long the reverb takes to blend in when the player enters.")]
    [SerializeField] private float fadeInDuration = 1f;

    [Tooltip("How long the reverb takes to blend out when the player leaves.")]
    [SerializeField] private float fadeOutDuration = 1.5f;

    [Header("Player Detection")]
    [SerializeField] private string playerTag = "Player";

    private static readonly List<ReverbZoneTrigger> insideZones = new List<ReverbZoneTrigger>();
    private static AudioReverbFilter targetFilter;
    private static ReverbZoneTrigger fadeOwner;
    private static Coroutine fadeCoroutine;

    private static ReverbSettings baselineSettings;
    private static bool baselineEnabled;

    private ReverbSettings targetSettings;
    private bool presetCaptured;
    private bool playerInside;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        insideZones.Clear();
        targetFilter = null;
        fadeOwner = null;
        fadeCoroutine = null;
        baselineSettings = default;
        baselineEnabled = false;
    }

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Start()
    {
        EnsureFilter();

        if (targetFilter == null)
        {
            Debug.LogWarning("ReverbZoneTrigger: No AudioReverbFilter found on the main camera. Add one to the player's main camera.", this);
            return;
        }

        CapturePreset();

        // Restore the camera's original reverb if no zone is currently active.
        if (insideZones.Count == 0)
        {
            targetFilter.reverbPreset = AudioReverbPreset.User;
            baselineSettings.Apply(targetFilter);
            targetFilter.enabled = baselineEnabled;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (playerInside || !other.CompareTag(playerTag))
        {
            return;
        }

        if (!EnsureFilter())
        {
            return;
        }

        if (!presetCaptured)
        {
            CapturePreset();
        }

        playerInside = true;
        insideZones.Add(this);
        RefreshActiveZone(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!playerInside || !other.CompareTag(playerTag))
        {
            return;
        }

        playerInside = false;
        insideZones.Remove(this);
        RefreshActiveZone(this);
    }

    private void OnDisable()
    {
        if (!playerInside)
        {
            return;
        }

        playerInside = false;
        insideZones.Remove(this);

        if (fadeOwner == this)
        {
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
            }

            fadeOwner = null;
            fadeCoroutine = null;
        }

        if (insideZones.Count > 0)
        {
            RefreshActiveZone(null);
        }
        else if (targetFilter != null)
        {
            // Cannot run a coroutine on a disabled object, so snap back to the baseline.
            targetFilter.reverbPreset = AudioReverbPreset.User;
            baselineSettings.Apply(targetFilter);
            targetFilter.enabled = baselineEnabled;
        }
    }

    private void CapturePreset()
    {
        if (presetCaptured || targetFilter == null)
        {
            return;
        }

        // Read the preset's values, then restore whatever the filter had before.
        ReverbSettings previous = ReverbSettings.Capture(targetFilter);

        targetFilter.reverbPreset = reverbPreset;
        targetSettings = ReverbSettings.Capture(targetFilter);

        targetFilter.reverbPreset = AudioReverbPreset.User;
        previous.Apply(targetFilter);

        presetCaptured = true;
    }

    private static bool EnsureFilter()
    {
        if (targetFilter != null)
        {
            return true;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return false;
        }

        targetFilter = mainCamera.GetComponent<AudioReverbFilter>();
        if (targetFilter == null)
        {
            targetFilter = mainCamera.gameObject.AddComponent<AudioReverbFilter>();
        }

        // Capture the camera's original reverb so leaving a zone restores it.
        baselineSettings = ReverbSettings.Capture(targetFilter);
        baselineEnabled = targetFilter.enabled;

        return true;
    }

    private static void RefreshActiveZone(ReverbZoneTrigger fallback)
    {
        if (!EnsureFilter())
        {
            return;
        }

        // Drop zones that were destroyed (for example, on scene unload).
        for (int i = insideZones.Count - 1; i >= 0; i--)
        {
            if (insideZones[i] == null)
            {
                insideZones.RemoveAt(i);
            }
        }

        ReverbZoneTrigger active = insideZones.Count > 0 ? insideZones[insideZones.Count - 1] : null;
        ReverbZoneTrigger runner = active != null ? active : fallback;

        if (runner == null)
        {
            return;
        }

        // Only one fade may write to the shared filter at a time.
        if (fadeOwner != null && fadeCoroutine != null)
        {
            fadeOwner.StopCoroutine(fadeCoroutine);
        }

        fadeOwner = runner;
        fadeCoroutine = null;

        bool fadingOut = active == null;
        ReverbSettings target = fadingOut ? baselineSettings : active.targetSettings;
        float duration = fadingOut ? runner.fadeOutDuration : active.fadeInDuration;

        if (!runner.isActiveAndEnabled)
        {
            // Cannot run a coroutine on a disabled object; apply instantly.
            targetFilter.reverbPreset = AudioReverbPreset.User;
            target.Apply(targetFilter);
            targetFilter.enabled = fadingOut ? baselineEnabled : true;
            return;
        }

        fadeCoroutine = runner.StartCoroutine(runner.FadeRoutine(target, duration, fadingOut));
    }

    private IEnumerator FadeRoutine(ReverbSettings target, float duration, bool fadingOut)
    {
        if (targetFilter == null)
        {
            yield break;
        }

        targetFilter.enabled = true;

        ReverbSettings start = ReverbSettings.Capture(targetFilter);

        // "User" unlocks the individual filter values without changing them.
        targetFilter.reverbPreset = AudioReverbPreset.User;
        start.Apply(targetFilter);

        if (duration <= 0f)
        {
            target.Apply(targetFilter);
        }
        else
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (targetFilter == null)
                {
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Smoothstep for an eased fade in and out.
                t = t * t * (3f - 2f * t);

                ReverbSettings.Lerp(start, target, t).Apply(targetFilter);
                yield return null;
            }

            if (targetFilter == null)
            {
                yield break;
            }

            target.Apply(targetFilter);
        }

        if (fadingOut)
        {
            targetFilter.enabled = baselineEnabled;
        }

        if (fadeOwner == this)
        {
            fadeOwner = null;
            fadeCoroutine = null;
        }
    }

    private struct ReverbSettings
    {
        public float dryLevel;
        public float room;
        public float roomHF;
        public float roomLF;
        public float decayTime;
        public float decayHFRatio;
        public float reflectionsLevel;
        public float reflectionsDelay;
        public float reverbLevel;
        public float reverbDelay;
        public float diffusion;
        public float density;
        public float hfReference;
        public float lfReference;

        public static ReverbSettings Capture(AudioReverbFilter filter)
        {
            return new ReverbSettings
            {
                dryLevel = filter.dryLevel,
                room = filter.room,
                roomHF = filter.roomHF,
                roomLF = filter.roomLF,
                decayTime = filter.decayTime,
                decayHFRatio = filter.decayHFRatio,
                reflectionsLevel = filter.reflectionsLevel,
                reflectionsDelay = filter.reflectionsDelay,
                reverbLevel = filter.reverbLevel,
                reverbDelay = filter.reverbDelay,
                diffusion = filter.diffusion,
                density = filter.density,
                hfReference = filter.hfReference,
                lfReference = filter.lfReference
            };
        }

        public void Apply(AudioReverbFilter filter)
        {
            filter.dryLevel = dryLevel;
            filter.room = room;
            filter.roomHF = roomHF;
            filter.roomLF = roomLF;
            filter.decayTime = decayTime;
            filter.decayHFRatio = decayHFRatio;
            filter.reflectionsLevel = reflectionsLevel;
            filter.reflectionsDelay = reflectionsDelay;
            filter.reverbLevel = reverbLevel;
            filter.reverbDelay = reverbDelay;
            filter.diffusion = diffusion;
            filter.density = density;
            filter.hfReference = hfReference;
            filter.lfReference = lfReference;
        }

        public static ReverbSettings Lerp(ReverbSettings a, ReverbSettings b, float t)
        {
            return new ReverbSettings
            {
                dryLevel = Mathf.Lerp(a.dryLevel, b.dryLevel, t),
                room = Mathf.Lerp(a.room, b.room, t),
                roomHF = Mathf.Lerp(a.roomHF, b.roomHF, t),
                roomLF = Mathf.Lerp(a.roomLF, b.roomLF, t),
                decayTime = Mathf.Lerp(a.decayTime, b.decayTime, t),
                decayHFRatio = Mathf.Lerp(a.decayHFRatio, b.decayHFRatio, t),
                reflectionsLevel = Mathf.Lerp(a.reflectionsLevel, b.reflectionsLevel, t),
                reflectionsDelay = Mathf.Lerp(a.reflectionsDelay, b.reflectionsDelay, t),
                reverbLevel = Mathf.Lerp(a.reverbLevel, b.reverbLevel, t),
                reverbDelay = Mathf.Lerp(a.reverbDelay, b.reverbDelay, t),
                diffusion = Mathf.Lerp(a.diffusion, b.diffusion, t),
                density = Mathf.Lerp(a.density, b.density, t),
                hfReference = Mathf.Lerp(a.hfReference, b.hfReference, t),
                lfReference = Mathf.Lerp(a.lfReference, b.lfReference, t)
            };
        }
    }
}
