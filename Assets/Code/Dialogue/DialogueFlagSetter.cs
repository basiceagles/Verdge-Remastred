using UnityEngine;

// Ставит и снимает флаги диалогов из игровых событий: UnityEvent, триггеров, кода.
// Флаги выбираются из реестра, поэтому переименование флага находит и этот компонент
public class DialogueFlagSetter : MonoBehaviour
{
    [SerializeField] private DialogueFlagEffect[] effects = new DialogueFlagEffect[0];

    public void Apply()
    {
        DialogueProgress.Apply(effects);
    }
}
