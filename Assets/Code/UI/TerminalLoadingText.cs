using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TerminalLoadingText : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text terminalText;
    [SerializeField] private ScrollRect scrollRect;

    [Header("Terminal Sentences")]
    [TextArea(1, 3)]
    [SerializeField]
    private List<string> sentences = new List<string>
    {
        "Welcome back!",
        " ",
        "V.E.R.D.G.E (C) 2195 Virtual Simulations, Inc.",
        "Model name: V.E.R.D.G.E VST_04",
        "MAC: B3 : A1 : 24 : 03 : DD : 3E",
        "Version: 0.2.1",
        " ",
        "Audio systems...     [OK]",
        "Video systems...     [OK]",
        "Sensors systems...     [OK]",
        "Cloud conncetion...     [OK]",
        " ",
        "Booting OC from SSD disk.",
        "Initalizing protocol V.E.R.D.G.E",
        "Device #1 detected!",
        "Device #1: selected!",
        "Loading main libraries",
        "System initialization complete."
    };

    [Header("Order")]
    [Tooltip("If enabled, sentences will appear in random order.")]
    [SerializeField] private bool randomizeOrder = false;

    [Header("Typing Settings")]
    [SerializeField] private float characterDelay = 0.02f;

    [Header("Line Settings")]
    [SerializeField] private float delayBetweenLines = 0.1f;

    [Header("Loop Settings")]
    [SerializeField] private bool loop = true;

    [SerializeField] private float delayBeforeRestart = 1f;

    private Coroutine terminalCoroutine;


    private void Start()
    {
        if (terminalText == null)
        {
            Debug.LogError(
                "TerminalLoadingText: Terminal Text reference is missing."
            );

            return;
        }

        // Enable word wrapping.
        terminalText.textWrappingMode = TextWrappingModes.Normal;

        // Allow the text to grow vertically.
        terminalText.overflowMode = TextOverflowModes.Overflow;

        // Disable manual scrolling.
        if (scrollRect != null)
        {
            scrollRect.vertical = false;
            scrollRect.horizontal = false;
            scrollRect.movementType =
                ScrollRect.MovementType.Clamped;
        }

        terminalCoroutine =
            StartCoroutine(RunTerminal());
    }


    private IEnumerator RunTerminal()
    {
        while (true)
        {
            ClearTerminal();

            // Create a copy of your sentences.
            List<string> lines =
                new List<string>(sentences);

            // Randomize only if enabled.
            if (randomizeOrder)
            {
                ShuffleList(lines);
            }

            // Go through every sentence.
            foreach (string sentence in lines)
            {
                yield return TypeLine(sentence);

                yield return new WaitForSecondsRealtime(
                    delayBetweenLines
                );
            }

            if (!loop)
                yield break;

            yield return new WaitForSecondsRealtime(
                delayBeforeRestart
            );
        }
    }


    private IEnumerator TypeLine(string sentence)
    {
        // Add a new line before this sentence.
        if (terminalText.text.Length > 0)
        {
            terminalText.text += "\n";
        }

        // Blank line.
        if (string.IsNullOrWhiteSpace(sentence))
        {
            ScrollToBottom();
            yield break;
        }

        // Add terminal prompt.
        terminalText.text += "> ";

        // Keep the text that existed before this line.
        string previousText =
            terminalText.text;

        // Type the sentence character by character.
        for (int i = 0; i < sentence.Length; i++)
        {
            terminalText.text =
                previousText +
                sentence.Substring(0, i + 1);

            ScrollToBottom();

            yield return new WaitForSecondsRealtime(
                characterDelay
            );
        }

        ScrollToBottom();
    }


    private void ClearTerminal()
    {
        terminalText.text = "";

        ScrollToBottom();
    }


    private void ScrollToBottom()
    {
        if (scrollRect == null)
            return;

        // Force Unity to update the text layout.
        Canvas.ForceUpdateCanvases();

        // Always move to the bottom.
        scrollRect.verticalNormalizedPosition = 0f;

        Canvas.ForceUpdateCanvases();

        scrollRect.verticalNormalizedPosition = 0f;
    }


    private void ShuffleList(List<string> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex =
                Random.Range(0, i + 1);

            string temp = list[i];

            list[i] = list[randomIndex];

            list[randomIndex] = temp;
        }
    }


    private void OnDisable()
    {
        if (terminalCoroutine != null)
        {
            StopCoroutine(terminalCoroutine);

            terminalCoroutine = null;
        }
    }
}