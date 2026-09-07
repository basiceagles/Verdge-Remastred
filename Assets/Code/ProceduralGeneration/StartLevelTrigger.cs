using UnityEngine;

public class StartLevelTrigger : MonoBehaviour
{
    [SerializeField] private string tagFilter = "Player";

    private GameObject targetMusicManager;
    private MusicManager musicManagerScript;
    private GameObject targetTimerManager;
    private Timer targetTimer;

    void Start()
    {
        targetMusicManager = GameObject.Find("MusicManager");
        if (targetMusicManager != null)
        {
            musicManagerScript = targetMusicManager.GetComponent<MusicManager>();
        }
        else if (MusicManager.Instance != null)
        {
            musicManagerScript = MusicManager.Instance;
        }

        targetTimerManager = GameObject.Find("TimerManager");
        if (targetTimerManager != null)
        {
            targetTimer = targetTimerManager.GetComponent<Timer>();
        }
        else if (Timer.Instance != null)
        {
            targetTimer = Timer.Instance;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.gameObject.CompareTag(tagFilter)) return;

        if (musicManagerScript != null)
        {
            musicManagerScript.PlayMusic();
        }

        if (targetTimer != null)
        {
            targetTimer.StartCountdown();
        }

        Destroy(gameObject);
    }
}
