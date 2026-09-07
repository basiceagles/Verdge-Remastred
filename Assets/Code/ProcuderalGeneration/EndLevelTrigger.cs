using TMPro;
using UnityEngine;

public class EndLevelTrigger : MonoBehaviour
{
    public GameObject targetDoor;
    [SerializeField] private string tagFilter = "Player";

    private SlideMetalDoorManager slideMetalDoorManager;
    private GameObject targetProcuderalGeneration;
    private LevelGenerator levelGenerator;
    private GameObject targetMusicManager;
    private MusicManager musicManagerScript;
    public GameObject targetPerkSelectorManager;
    public GameObject targetPerkSelector;
    // public PerkSelectorScript perkSelector;
    public Animator perkSelectorAnimator;
    private GameObject targetTimerManager;
    private Timer targetTimer;
    private GameObject cameraTarget;
    // private RedEyeDetector redEyeDetector;
    private GameObject cycleIntTextTarget;
    private TMP_Text cycleIntText;
    private int currentCycle = 0;

    void Start()
    {
        if (targetDoor != null)
        {
            slideMetalDoorManager = targetDoor.GetComponent<SlideMetalDoorManager>();
        }

        targetProcuderalGeneration = GameObject.Find("ProcuderalGeneration");
        if (targetProcuderalGeneration != null)
        {
            levelGenerator = targetProcuderalGeneration.GetComponent<LevelGenerator>();
        }
        // else if (LevelGenerator.Instance != null)
        // {
        //     levelGenerator = LevelGenerator.Instance;
        // }

        targetMusicManager = GameObject.Find("MusicManager");
        if (targetMusicManager != null)
        {
            musicManagerScript = targetMusicManager.GetComponent<MusicManager>();
        }
        else if (MusicManager.Instance != null)
        {
            musicManagerScript = MusicManager.Instance;
        }

        targetPerkSelectorManager = GameObject.Find("PerkSelectorManager");
        // if (targetPerkSelectorManager != null)
        // {
        //     perkSelector = targetPerkSelectorManager.GetComponent<PerkSelectorScript>();
        // }
        // else if (PerkSelectorScript.Instance != null)
        // {
        //     perkSelector = PerkSelectorScript.Instance;
        // }

        targetPerkSelector = GameObject.Find("PerkSelector");
        if (targetPerkSelector != null)
        {
            perkSelectorAnimator = targetPerkSelector.GetComponent<Animator>();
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

        cameraTarget = GameObject.Find("Main Camera");
        if (cameraTarget == null && Camera.main != null)
        {
            cameraTarget = Camera.main.gameObject;
        }
        // if (cameraTarget != null)
        // {
        //     redEyeDetector = cameraTarget.GetComponent<RedEyeDetector>();
        // }

        cycleIntTextTarget = GameObject.Find("CycleIntTextUI");
        if (cycleIntTextTarget != null)
        {
            cycleIntText = cycleIntTextTarget.GetComponent<TMP_Text>();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.gameObject.CompareTag(tagFilter)) return;

        // if (perkSelector != null)
        // {
        //     perkSelector.OpenPerkMenu();
        // }

        if (perkSelectorAnimator != null)
        {
            perkSelectorAnimator.Play("PerkSelectorMenu");
        }

        if (slideMetalDoorManager != null)
        {
            slideMetalDoorManager.CloseDoor();
        }

        if (levelGenerator != null)
        {
            levelGenerator.RestartGeneration();
            levelGenerator.cycle++;
            levelGenerator.numberOfLevels++;
            currentCycle = levelGenerator.cycle;

            if (cycleIntText != null)
            {
                cycleIntText.text = currentCycle.ToString();
            }
        }

        if (musicManagerScript != null)
        {
            musicManagerScript.StopPlayingMusic();
        }

        // if (redEyeDetector != null)
        // {
        //     redEyeDetector.FindRedEyeGameobjects();
        // }

        if (targetTimer != null)
        {
            targetTimer.StopAndReset();
        }

        Destroy(gameObject);
    }
}
