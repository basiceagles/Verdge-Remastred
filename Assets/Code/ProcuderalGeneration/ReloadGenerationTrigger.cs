using UnityEngine;

public class ReloadGenerationTrigger : MonoBehaviour
{
    [SerializeField] private string tagFilter = "Player";

    private LevelGenerator levelGenerator;

    void Start()
    {
        FindLevelGenerator();
    }

    private void FindLevelGenerator()
    {
        GameObject targetProcuderalGeneration = GameObject.Find("ProcuderalGeneration");
        if (targetProcuderalGeneration != null)
        {
            levelGenerator = targetProcuderalGeneration.GetComponent<LevelGenerator>();
        }

        if (levelGenerator == null)
        {
            levelGenerator = FindFirstObjectByType<LevelGenerator>();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.gameObject.CompareTag(tagFilter)) return;

        ReloadGeneration();
        Destroy(gameObject);
    }

    private void ReloadGeneration()
    {
        if (levelGenerator == null)
        {
            FindLevelGenerator();
        }

        if (levelGenerator != null)
        {
            levelGenerator.RestartGeneration();
        }
    }
}
