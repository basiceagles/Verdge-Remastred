using UnityEngine;

public class Grinder : MonoBehaviour
{
    [Header("Animations")]
    [SerializeField] private AnimationClip enterAnimation;
    [SerializeField] private AnimationClip exitAnimation;
    [SerializeField] private AnimationClip insertAnimation;
    public Animator animator;

    [Header("Animation Settings")]
    [SerializeField] private string playerTag = "Player";

    [Header("Tool Tip Settings")]
    [SerializeField] private GameObject toolTipUI;
    public int timeToAdd = 15;

    [Header("Audio Sources")]
    public AudioSource openAudioSource;
    public AudioSource closeAudioSource;
    public AudioSource grinderAudioSource;
    public AudioSource insertAudioSource;

    private GameObject targetTimerManager;
    private Timer targetTimer;

    private void Start()
    {
        targetTimerManager = GameObject.Find("TimerManager");
        if (targetTimerManager != null)
        {
            targetTimer = targetTimerManager.GetComponent<Timer>();
        }

        if (toolTipUI != null)
        {
            toolTipUI.SetActive(false);
        }
    }

    public void PlayOpenAnimation()
    {
        if (enterAnimation != null) PlayAnimation(enterAnimation.name);
        if (openAudioSource != null) openAudioSource.Play();
        if (grinderAudioSource != null) grinderAudioSource.Play();
    }

    public void PlayCloseAnimation()
    {
        if (exitAnimation != null) PlayAnimation(exitAnimation.name);
        if (closeAudioSource != null) closeAudioSource.Play();
        if (grinderAudioSource != null) grinderAudioSource.Stop();
    }

    public void ShowUITip()
    {
        if (toolTipUI != null)
        {
            toolTipUI.SetActive(true);
        }
    }

    public void HideUITip()
    {
        if (toolTipUI != null)
        {
            toolTipUI.SetActive(false);
        }
    }

    private void PlayAnimation(string animationName)
    {
        if (animator == null || string.IsNullOrEmpty(animationName)) return;
        animator.Play(animationName);
    }

    public void GrinderInsertNode()
    {
        if (targetTimer == null)
        {
            targetTimer = FindObjectOfType<Timer>();
        }

        if (targetTimer != null)
        {
            targetTimer.AddTime(timeToAdd);
        }

        if (insertAudioSource != null)
        {
            insertAudioSource.Play();
        }

        if (insertAnimation != null)
        {
            PlayAnimation(insertAnimation.name);
        }
    }
}
