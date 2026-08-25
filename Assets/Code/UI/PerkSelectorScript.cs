using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PerkSelectorScript : MonoBehaviour
{
    public static PerkSelectorScript Instance { get; private set; }

    [Header("Object Settings")]
    public GameObject[] objectsArray;
    public int amountToActivate = 2;
    public bool isPerkMenuOpen = false;

    private PlayerController playerController;
    private GameObject cycleIntTextTarget;
    private TMP_Text cycleIntText;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    void Start()
    {
        playerController = FindObjectOfType<PlayerController>();

        cycleIntTextTarget = GameObject.Find("CycleIntTextUI");
        if (cycleIntTextTarget != null)
        {
            cycleIntText = cycleIntTextTarget.GetComponent<TMP_Text>();
        }
    }

    public void OpenPerkMenu()
    {
        isPerkMenuOpen = true;

        if (playerController == null)
        {
            playerController = FindObjectOfType<PlayerController>();
        }

        if (playerController != null)
        {
            playerController.SetCameraMovementEnabled(false);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        ActivateRandomObjects();
    }

    public void ClosePerkMenu()
    {
        isPerkMenuOpen = false;

        if (playerController == null)
        {
            playerController = FindObjectOfType<PlayerController>();
        }

        if (playerController != null)
        {
            playerController.SetCameraMovementEnabled(true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void ActivateRandomObjects()
    {
        if (objectsArray == null || objectsArray.Length == 0)
        {
            return;
        }

        foreach (GameObject obj in objectsArray)
        {
            if (obj != null)
                obj.SetActive(false);
        }

        if (amountToActivate <= 0)
        {
            return;
        }

        int targetCount = Mathf.Min(amountToActivate, objectsArray.Length);

        for (int i = 0; i < targetCount; i++)
        {
            GameObject randomObject = GetRandomInactiveObject();
            if (randomObject != null)
            {
                randomObject.SetActive(true);
            }
        }
    }

    private GameObject GetRandomInactiveObject()
    {
        List<GameObject> inactiveObjects = new List<GameObject>();

        foreach (GameObject obj in objectsArray)
        {
            if (obj != null && !obj.activeInHierarchy)
            {
                inactiveObjects.Add(obj);
            }
        }

        if (inactiveObjects.Count == 0)
            return null;

        int randomIndex = Random.Range(0, inactiveObjects.Count);
        return inactiveObjects[randomIndex];
    }
}
