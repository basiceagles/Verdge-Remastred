using UnityEngine;

// Показывает значок над NPC, когда у него есть новая встреча или реакция.
// Проверка только при изменении прогресса, а не каждый кадр
public class DialogueNewMarker : MonoBehaviour
{
    [SerializeField] private DialogueStarterByName starter;
    [SerializeField] private GameObject marker;

    private void Awake()
    {
        if (starter == null)
            starter = GetComponentInParent<DialogueStarterByName>();
    }

    private void OnEnable()
    {
        DialogueProgress.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        DialogueProgress.Changed -= Refresh;
    }

    public void Refresh()
    {
        if (marker == null) return;

        NpcDialogueSet set = starter != null ? starter.DialogueSet : null;
        marker.SetActive(set != null && set.HasSomethingNew());
    }
}
