using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HideUIOverlays : MonoBehaviour
{
    public Button[] buttons;
    public GameObject[] overlays;
    public GameObject[] images;
    public Button firstSelectedButton;

    private void Start()
    {
        if (buttons != null)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                if (buttons[i] != null)
                {
                    buttons[i].onClick.AddListener(() => OnButtonClicked(index));
                }
            }
        }

        if (firstSelectedButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(firstSelectedButton.gameObject);
        }
    }

    private void OnButtonClicked(int index)
    {
        HideAllOverlays();

        if (overlays != null && index >= 0 && index < overlays.Length && overlays[index] != null)
        {
            overlays[index].SetActive(true);
        }

        if (images != null && index >= 0 && index < images.Length && images[index] != null)
        {
            images[index].SetActive(true);
        }
    }

    private void HideAllOverlays()
    {
        if (overlays != null)
        {
            foreach (GameObject overlay in overlays)
            {
                if (overlay != null) overlay.SetActive(false);
            }
        }

        if (images != null)
        {
            foreach (GameObject image in images)
            {
                if (image != null) image.SetActive(false);
            }
        }
    }
}
