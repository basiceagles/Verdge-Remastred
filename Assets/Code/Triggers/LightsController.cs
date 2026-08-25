using System.Collections.Generic;
using SmallHedge.SoundManager;
using UnityEngine;

public class LightsController : MonoBehaviour
{
    [Header("Light Objects")]
    [Tooltip("Drag and drop GameObjects with animators here")]
    public GameObject[] lightObjects;
    public GameObject[] lampObjects;

    [Header("Shutdown Settings")]
    [Tooltip("Chance of lights shutting down (0-100%)")]
    [Range(0, 100)]
    public float shutdownChance = 30f;

    private List<Animator> lightAnimators = new List<Animator>();
    private List<Animator> lampAnimators = new List<Animator>();

    void Start()
    {
        GetAnimatorComponents();
    }

    void GetAnimatorComponents()
    {
        lightAnimators.Clear();
        lampAnimators.Clear();

        if (lightObjects != null)
        {
            foreach (GameObject lightObject in lightObjects)
            {
                if (lightObject != null)
                {
                    Animator animator = lightObject.GetComponent<Animator>();
                    if (animator != null)
                    {
                        lightAnimators.Add(animator);
                    }
                }
            }
        }

        if (lampObjects != null)
        {
            foreach (GameObject lampObject in lampObjects)
            {
                if (lampObject != null)
                {
                    Animator animator = lampObject.GetComponent<Animator>();
                    if (animator != null)
                    {
                        lampAnimators.Add(animator);
                    }
                }
            }
        }
    }

    public void LightsShutdownMethod()
    {
        float randomValue = Random.Range(0f, 100f);

        if (randomValue <= shutdownChance)
        {
            TriggerShutdownAnimation();
        }
    }

    void TriggerShutdownAnimation()
    {
        SoundManager.PlaySound(SoundType.LIGHTBREAK);

        foreach (Animator animator in lightAnimators)
        {
            if (animator != null)
            {
                animator.Play("LightShutdown");
            }
        }

        foreach (Animator animator in lampAnimators)
        {
            if (animator != null)
            {
                animator.Play("LampShutdown");
            }
        }
    }
}
