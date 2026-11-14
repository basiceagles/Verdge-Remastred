using UnityEngine;

// Меняет счетчики диалогов из игровых событий: конец забега, смерть, победа над боссом.
// Вызывай Apply() из UnityEvent или кода
public class DialogueCounterChanger : MonoBehaviour
{
    [SerializeField] private DialogueCounterChange[] changes = new DialogueCounterChange[0];

    public void Apply()
    {
        DialogueProgress.Apply(changes);
    }
}
