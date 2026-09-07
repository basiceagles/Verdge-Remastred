using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class RedEyeDetector : MonoBehaviour
{
    [Header("Detection Settings")]
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private string targetTag = "RedEye";
    [SerializeField] private LayerMask obstacleLayers = -1;
    [SerializeField] private float bufferTime = 0.1f;

    [Header("Fill Settings")]
    [SerializeField] private float fillDuration = 1f;
    [SerializeField] private float maxFillValue = 1f;

    [Header("Debug")]
    [SerializeField] private float currentFillValue = 0f;
    [SerializeField] private bool isRedEyeVisible = false;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private string deadSceneName;
    [SerializeField] private GameObject playerTarget;

    private Camera mainCamera;
    public List<GameObject> redEyeObjects;
    private GameObject currentRedEyeObject;
    private Coroutine fillCoroutine;
    private CameraShake cameraShake;
    private PlayerController playerController;
    private float lastVisibleTime = 0f;
    private GameObject enemyOverlayManagerTarget;
    private EnemyOverlayManager enemyOverlayManager;

    private GameObject globalVolumeTarget;
    private Volume globalVolume;

    private LensDistortion lensDistortion;
    private ChromaticAberration chromaticAberration;

    public System.Action<float> OnFillValueChanged;
    public System.Action OnFillComplete;
    public System.Action OnRedEyeDetected;
    public System.Action OnRedEyeLost;

    void Start()
    {
        if (playerTarget != null)
        {
            playerController = playerTarget.GetComponent<PlayerController>();
        }
        if (playerController == null)
        {
            playerController = FindObjectOfType<PlayerController>();
        }

        enemyOverlayManagerTarget = GameObject.Find("EnemyOverlaysManager");
        if (enemyOverlayManagerTarget != null)
        {
            enemyOverlayManager = enemyOverlayManagerTarget.GetComponent<EnemyOverlayManager>();
        }
        else if (EnemyOverlayManager.Instance != null)
        {
            enemyOverlayManager = EnemyOverlayManager.Instance;
        }

        globalVolumeTarget = GameObject.Find("Global Volume");
        if (globalVolumeTarget != null)
        {
            globalVolume = globalVolumeTarget.GetComponent<Volume>();
            if (globalVolume != null && globalVolume.profile != null)
            {
                globalVolume.profile.TryGet(out lensDistortion);
                globalVolume.profile.TryGet(out chromaticAberration);
            }
        }

        mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraShake = mainCamera.GetComponent<CameraShake>();
        }

        currentFillValue = 0f;
        redEyeObjects = new List<GameObject>();
        Invoke(nameof(FindRedEyeGameobjects), 0.1f);
    }

    public void FindRedEyeGameobjects()
    {
        GameObject[] foundObjects = GameObject.FindGameObjectsWithTag(targetTag);

        redEyeObjects.Clear();
        if (foundObjects != null && foundObjects.Length > 0)
        {
            redEyeObjects.AddRange(foundObjects);
            Debug.Log($"Found {redEyeObjects.Count} RedEye objects in scene");
        }
    }

    void Update()
    {
        redEyeObjects.RemoveAll(obj => obj == null);

        bool wasVisible = isRedEyeVisible;
        GameObject previousRedEye = currentRedEyeObject;

        bool currentObjectIsVisible = currentRedEyeObject != null && IsObjectVisible(currentRedEyeObject);

        if (currentObjectIsVisible)
        {
            lastVisibleTime = Time.time;
        }

        FindCurrentRedEye();

        if (currentRedEyeObject == null || mainCamera == null)
        {
            if (wasVisible)
            {
                StopFillCoroutine();
            }
            return;
        }

        bool isVisibleWithBuffer = currentObjectIsVisible || (Time.time - lastVisibleTime <= bufferTime);
        isRedEyeVisible = isVisibleWithBuffer;

        if (!wasVisible && isRedEyeVisible)
        {
            StartFillCoroutine();
            OnRedEyeDetected?.Invoke();
        }
        else if (wasVisible && !isRedEyeVisible)
        {
            StopFillCoroutine();
            OnRedEyeLost?.Invoke();
        }

        if (audioSource != null)
        {
            audioSource.volume = currentFillValue;
        }

        if (currentFillValue >= maxFillValue && currentRedEyeObject != null)
        {
            StopFillCoroutine();
            Destroy(currentRedEyeObject);
            redEyeObjects.Remove(currentRedEyeObject);
            currentRedEyeObject = null;

            if (playerController != null && playerController.isDamaged)
            {
                if (!string.IsNullOrEmpty(deadSceneName))
                {
                    SceneManager.LoadScene(deadSceneName);
                }
            }
            else
            {
                if (playerController != null)
                {
                    playerController.isDamaged = true;
                }
                if (enemyOverlayManager != null)
                {
                    enemyOverlayManager.CallRedEyeOverlay();
                }
            }
        }

        if (lensDistortion != null)
            lensDistortion.intensity.value = -currentFillValue;

        if (chromaticAberration != null)
            chromaticAberration.intensity.value = currentFillValue;
    }

    private void FindCurrentRedEye()
    {
        GameObject closestVisibleRedEye = null;
        float closestDistance = Mathf.Infinity;
        bool foundCurrentObject = false;

        foreach (GameObject redEye in redEyeObjects)
        {
            if (redEye == null) continue;

            if (IsObjectVisible(redEye))
            {
                float distance = Vector3.Distance(mainCamera.transform.position, redEye.transform.position);

                if (redEye == currentRedEyeObject)
                {
                    foundCurrentObject = true;
                }

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestVisibleRedEye = redEye;
                }
            }
        }

        if (foundCurrentObject && currentRedEyeObject != null)
        {
            return;
        }

        if (closestVisibleRedEye != null && closestVisibleRedEye != currentRedEyeObject)
        {
            if (currentRedEyeObject != null && fillCoroutine != null)
            {
                StopFillCoroutine();
            }

            currentRedEyeObject = closestVisibleRedEye;
            lastVisibleTime = Time.time;
        }
    }

    private bool IsObjectVisible(GameObject targetObject)
    {
        if (targetObject == null || mainCamera == null) return false;

        float distance = Vector3.Distance(mainCamera.transform.position, targetObject.transform.position);
        if (distance > detectionRange) return false;

        Vector3 screenPoint = mainCamera.WorldToViewportPoint(targetObject.transform.position);

        bool onScreen = screenPoint.z > 0 &&
                        screenPoint.x >= -0.05f && screenPoint.x <= 1.05f &&
                        screenPoint.y >= -0.05f && screenPoint.y <= 1.05f;

        if (!onScreen) return false;

        return HasLineOfSight(targetObject);
    }

    private bool HasLineOfSight(GameObject targetObject)
    {
        if (mainCamera == null || targetObject == null) return false;

        Vector3 cameraPosition = mainCamera.transform.position;
        Vector3 targetPosition = targetObject.transform.position;

        Vector3 billboardForward = targetObject.transform.forward;
        Vector3 adjustedTargetPosition = targetPosition + billboardForward * 0.1f;

        Vector3 direction = (adjustedTargetPosition - cameraPosition).normalized;
        float distance = Vector3.Distance(cameraPosition, adjustedTargetPosition);

        if (Physics.Raycast(cameraPosition, direction, out RaycastHit hit, distance, obstacleLayers))
        {
            if (hit.collider.gameObject == targetObject || hit.collider.transform.IsChildOf(targetObject.transform))
            {
                return true;
            }
            return false;
        }

        return true;
    }

    private void StartFillCoroutine()
    {
        if (fillCoroutine != null)
        {
            StopCoroutine(fillCoroutine);
        }

        fillCoroutine = StartCoroutine(FillCoroutine());

        if (audioSource != null && !audioSource.isPlaying)
        {
            audioSource.Play();
        }
    }

    private void StopFillCoroutine()
    {
        if (fillCoroutine != null)
        {
            StopCoroutine(fillCoroutine);
            fillCoroutine = null;
        }

        currentFillValue = 0f;
        OnFillValueChanged?.Invoke(currentFillValue);

        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

    private IEnumerator FillCoroutine()
    {
        float startValue = currentFillValue;
        float timer = 0f;
        float targetValue = maxFillValue;

        while (timer < fillDuration && isRedEyeVisible && currentRedEyeObject != null)
        {
            timer += Time.deltaTime;
            float progress = Mathf.Clamp01(timer / fillDuration);

            float newFillValue = Mathf.Lerp(startValue, targetValue, progress);

            if (!Mathf.Approximately(newFillValue, currentFillValue))
            {
                currentFillValue = newFillValue;
                OnFillValueChanged?.Invoke(currentFillValue);
            }

            yield return null;
        }

        if (isRedEyeVisible && currentRedEyeObject != null && currentFillValue < targetValue)
        {
            currentFillValue = targetValue;
            OnFillValueChanged?.Invoke(currentFillValue);
            OnFillComplete?.Invoke();
        }

        fillCoroutine = null;
    }
}
