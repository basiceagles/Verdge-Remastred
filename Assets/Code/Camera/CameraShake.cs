using System.Collections;
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [Header("Shake Settings")]
    [SerializeField] private float shakeDuration = 0.5f;
    [SerializeField] private float shakeMagnitude = 0.1f;
    [SerializeField] private float dampingSpeed = 1.0f;

    private Vector3 initialPosition;
    private Coroutine shakeCoroutine;
    private Coroutine constantShakeCoroutine;
    private Coroutine smoothConstantShakeCoroutine;
    private bool isShaking = false;
    private bool isConstantShaking = false;
    private bool isSmoothConstantShaking = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    private void Start()
    {
        initialPosition = transform.localPosition;
    }

    /// <summary>
    /// Starts constant camera shaking that smoothly increases from 0.1 to 1 magnitude over adjustable time
    /// </summary>
    public void ConstantlyShakeStartSmoothly(float rampUpTime = 1.0f)
    {
        if (isSmoothConstantShaking) return;

        if (smoothConstantShakeCoroutine != null)
        {
            StopCoroutine(smoothConstantShakeCoroutine);
        }

        smoothConstantShakeCoroutine = StartCoroutine(SmoothConstantShakeCoroutine(rampUpTime));
        isSmoothConstantShaking = true;
    }

    private IEnumerator SmoothConstantShakeCoroutine(float rampUpTime)
    {
        isSmoothConstantShaking = true;
        initialPosition = transform.localPosition;

        float elapsed = 0f;
        float startMagnitude = 0.1f;
        float targetMagnitude = 1.0f;

        while (elapsed < rampUpTime)
        {
            float currentMagnitude = Mathf.Lerp(startMagnitude, targetMagnitude, elapsed / rampUpTime);
            transform.localPosition = initialPosition + Random.insideUnitSphere * currentMagnitude;
            elapsed += Time.deltaTime;
            yield return null;
        }

        while (true)
        {
            transform.localPosition = initialPosition + Random.insideUnitSphere * targetMagnitude;
            yield return null;
        }
    }

    public void ConstantlyShakeStopSmoothly()
    {
        if (smoothConstantShakeCoroutine != null)
        {
            StopCoroutine(smoothConstantShakeCoroutine);
            transform.localPosition = initialPosition;
            isSmoothConstantShaking = false;
            smoothConstantShakeCoroutine = null;
        }
    }

    public void ConstantlyShakeStart()
    {
        if (isConstantShaking) return;

        if (constantShakeCoroutine != null)
        {
            StopCoroutine(constantShakeCoroutine);
        }

        constantShakeCoroutine = StartCoroutine(ConstantShakeCoroutine());
        isConstantShaking = true;
    }

    public void ConstantlyShakeStop()
    {
        if (constantShakeCoroutine != null)
        {
            StopCoroutine(constantShakeCoroutine);
            transform.localPosition = initialPosition;
            isConstantShaking = false;
            constantShakeCoroutine = null;
        }
    }

    private IEnumerator ConstantShakeCoroutine()
    {
        isConstantShaking = true;
        initialPosition = transform.localPosition;

        while (true)
        {
            transform.localPosition = initialPosition + Random.insideUnitSphere * shakeMagnitude;
            yield return null;
        }
    }

    public void Shake()
    {
        if (!enabled) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }

        shakeCoroutine = StartCoroutine(ShakeCoroutine(shakeDuration, shakeMagnitude));
    }

    public void Shake(float duration, float magnitude)
    {
        if (!enabled) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }

        shakeCoroutine = StartCoroutine(ShakeCoroutine(duration, magnitude));
    }

    private IEnumerator ShakeCoroutine(float duration, float magnitude)
    {
        isShaking = true;
        initialPosition = transform.localPosition;
        float elapsed = 0.0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            transform.localPosition = new Vector3(initialPosition.x + x, initialPosition.y + y, initialPosition.z);

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localPosition = initialPosition;
        isShaking = false;
        shakeCoroutine = null;
    }

    public bool IsShaking() => isShaking || isConstantShaking || isSmoothConstantShaking;
}
