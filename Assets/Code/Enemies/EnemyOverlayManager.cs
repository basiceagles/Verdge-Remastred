using UnityEngine;

public class EnemyOverlayManager : MonoBehaviour
{
    public static EnemyOverlayManager Instance { get; private set; }

    [SerializeField] private GameObject redEyeOverlay;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    public void CallRedEyeOverlay()
    {
        if (redEyeOverlay != null)
        {
            redEyeOverlay.SetActive(true);
        }
    }
}
