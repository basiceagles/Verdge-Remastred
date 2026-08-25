using System.Collections;
using UnityEngine;

public class LightingFader : MonoBehaviour
{
    [Header("Lighting Colors")]
    public Vector3 outsideColor = new Vector3(121f, 121f, 121f);
    public Vector3 roomColor = new Vector3(57f, 57f, 57f);

    [Header("Fade Settings")]
    public float fadeTime = 1.5f;

    private Coroutine currentFadeCoroutine;

    public void CallFadeIn()
    {
        if (currentFadeCoroutine != null)
        {
            StopCoroutine(currentFadeCoroutine);
        }

        Color startColor = Vector3ToColor(outsideColor);
        Color targetColor = Vector3ToColor(roomColor);

        currentFadeCoroutine = StartCoroutine(FadeLightingColor(startColor, targetColor, fadeTime));
    }

    public void CallFadeOut()
    {
        if (currentFadeCoroutine != null)
        {
            StopCoroutine(currentFadeCoroutine);
        }

        Color startColor = Vector3ToColor(roomColor);
        Color targetColor = Vector3ToColor(outsideColor);

        currentFadeCoroutine = StartCoroutine(FadeLightingColor(startColor, targetColor, fadeTime));
    }

    private IEnumerator FadeLightingColor(Color startColor, Color targetColor, float duration)
    {
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);

            Color currentColor = Color.Lerp(startColor, targetColor, t);
            RenderSettings.ambientLight = currentColor;

            yield return null;
        }

        RenderSettings.ambientLight = targetColor;
        currentFadeCoroutine = null;
    }

    private Color Vector3ToColor(Vector3 colorVector)
    {
        return new Color(colorVector.x / 255f, colorVector.y / 255f, colorVector.z / 255f);
    }
}
