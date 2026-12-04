using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;
using UnityEngine.Localization;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Events;
using SmallHedge.SoundManager;

public class DialoguesSystem : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TextMeshProUGUI dialogueText;
    [SerializeField] private TextMeshProUGUI npcNameText;

    [Header("Dialogue Data")]
    [SerializeField] private DialogueDataNPC[] dialogues;

    [Header("Settings")]
    [SerializeField] private int startDialogueIndex = 0;
    [SerializeField] private bool dontHideOnClick = false;
    [SerializeField] private PlayerController playerController;

    private int currentDialogueIndex = -1;
    private int currentNpcLineIndex = 0;
    private bool isDialogueActive = false;
    private bool isShowingPlayerResponse = false;

    [Header("Text Effects")]
    [SerializeField] private bool enableTextShake = false;
    [SerializeField][Range(0f, 10f)] private float shakeIntensity = 1f;
    [SerializeField][Range(0.01f, 0.5f)] private float shakeSpeed = 0.1f;

    private Coroutine typewriterCoroutine;
    private bool isTyping = false;
    private SoundType currentDialogueSound;

    [Header("Post-Dialogue Events")]
    [SerializeField] private List<UnityEvent> postDialogueEvents = new List<UnityEvent>();

    [Header("Choices")]
    [SerializeField] private Transform choicesContainer;
    [SerializeField] private Button choiceButtonTemplate;

    // Запасные настройки на случай, если ассета DialogueSettings нет. Основные задаются в нем
    [SerializeField, HideInInspector] private LocalizedString playerName = new LocalizedString();
    [SerializeField, HideInInspector] private DialogueTypingSound playerTypingSound = new DialogueTypingSound();
    [SerializeField, HideInInspector] private DialogueTypingSound defaultNpcTypingSound = new DialogueTypingSound();
    [SerializeField, HideInInspector] private AudioMixerGroup typingMixerGroup;

    [Header("Typing Sound")]
    // Если пусто, создается сам. Звуки печати задаются в ассете DialogueSettings
    [SerializeField] private AudioSource typingSource;

    // Голос персонажа, с которым сейчас разговор
    private DialogueTypingSound currentNpcVoice;
    private DialogueTypingSound activeTypingSound;
    private AudioClip activeTypingClip;
    private int typedLetters;
    // Вариант, который герой сейчас произносит репликой. Следующий клик ведет в его узел
    private DialogueChoice pendingChoice;

    private DialogueDataNPC currentData;
    private DialogueNode currentNode;
    private DialogueActor currentActor;
    private bool isShowingChoices = false;
    private bool pendingChoices = false;
    private int choiceFrame = -1;
    private int emptyNodeJumps = 0;
    private readonly List<Button> choiceButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> choiceLabels = new List<TextMeshProUGUI>();
    private readonly List<DialogueChoice> visibleChoices = new List<DialogueChoice>();

    public event Action DialogueStarted;
    public event Action DialogueEnded;
    // Только когда диалог дошел до конца, а не был прерван
    public event Action<DialogueDataNPC> DialogueFinished;

    void Start()
    {
        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

        if (choiceButtonTemplate != null)
            choiceButtonTemplate.gameObject.SetActive(false);

        if (typingSource == null)
        {
            typingSource = gameObject.AddComponent<AudioSource>();
            typingSource.playOnAwake = false;
            typingSource.spatialBlend = 0f;
        }
        AudioMixerGroup mixerGroup = Settings != null ? Settings.typingMixerGroup : typingMixerGroup;
        if (mixerGroup != null)
            typingSource.outputAudioMixerGroup = mixerGroup;

        HideDialogue();
    }

    void Update()
    {
        if (!isDialogueActive)
            return;

        if (pendingChoices && !isTyping)
        {
            ShowChoices();
        }

        if (isShowingChoices)
        {
            int count = Mathf.Min(visibleChoices.Count, 9);
            for (int i = 0; i < count; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectChoice(i);
                    break;
                }
            }
            return;
        }

        // Клик по кнопке варианта не должен сразу листать следующую реплику
        if (Time.frameCount == choiceFrame)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            if (isTyping)
            {
                CompleteCurrentLineInstantly();
            }
            else
            {
                AdvanceDialogue();
            }
        }
    }

    private void AdvanceDialogue()
    {
        DialogueDataNPC data = currentData;

        if (data.HasNodes)
        {
            if (pendingChoice != null)
            {
                DialogueChoice spoken = pendingChoice;
                pendingChoice = null;
                isShowingPlayerResponse = false;
                EnterNode(data.FindNode(spoken.targetNodeId));
                return;
            }

            if (currentNode != null)
                ShowNextNodeLine();
            return;
        }

        if (isShowingPlayerResponse)
        {
            isShowingPlayerResponse = false;
            currentNpcLineIndex++;

            if (currentNpcLineIndex >= data.lines.Length)
            {
                FinishDialogue();
            }
            else
            {
                ShowCurrentNpcLine();
            }
        }
        else
        {
            PlayerResponse response = data.GetPlayerResponseAfter(currentNpcLineIndex);

            if (response != null)
            {
                ShowPlayerResponse(response);
            }
            else
            {
                currentNpcLineIndex++;

                if (currentNpcLineIndex >= data.lines.Length)
                {
                    FinishDialogue();
                }
                else
                {
                    ShowCurrentNpcLine();
                }
            }
        }
    }

    public void StartDialogue(int index)
    {
        if (dialogues == null || dialogues.Length == 0)
            return;

        if (index < 0 || index >= dialogues.Length)
            return;

        BeginDialogue(dialogues[index], index, null, null);
    }

    // Для диалогов, которых нет в массиве dialogues на сцене
    public void StartDialogueAsset(DialogueDataNPC data)
    {
        if (data == null)
            return;

        int index = dialogues != null ? Array.IndexOf(dialogues, data) : -1;
        BeginDialogue(data, index, null, null);
    }

    // actor может быть null, тогда собеседник не анимируется
    public void StartDialogueAsset(DialogueDataNPC data, DialogueActor actor)
    {
        if (data == null)
            return;

        int index = dialogues != null ? Array.IndexOf(dialogues, data) : -1;
        BeginDialogue(data, index, actor, null);
    }

    // npcVoice это голос персонажа. null или без клипа значит базовый звук NPC
    public void StartDialogueAsset(DialogueDataNPC data, DialogueActor actor, DialogueTypingSound npcVoice)
    {
        if (data == null)
            return;

        int index = dialogues != null ? Array.IndexOf(dialogues, data) : -1;
        BeginDialogue(data, index, actor, npcVoice);
    }

    private void BeginDialogue(DialogueDataNPC data, int index, DialogueActor actor, DialogueTypingSound npcVoice)
    {
        if (data == null)
            return;

        HideChoices();

        if (currentActor != null && currentActor != actor)
            currentActor.EndDialogue();
        currentActor = actor;
        if (currentActor != null)
            currentActor.BeginDialogue(data.defaultAnimation);

        currentData = data;
        currentNode = null;
        pendingChoice = null;
        currentNpcVoice = npcVoice;
        currentDialogueIndex = index;
        currentNpcLineIndex = 0;
        isShowingPlayerResponse = false;
        isDialogueActive = true;

        if (playerController != null)
        {
            playerController.SetMovementEnabled(false);
            playerController.SetCameraMovementEnabled(false);
        }

        ShowDialogue();

        if (data.HasNodes)
        {
            DialogueStarted?.Invoke();
            emptyNodeJumps = 0;
            EnterNode(data.nodes[0]);
            return;
        }

        ShowCurrentNpcLine();

        DialogueStarted?.Invoke();
    }

    private void ShowCurrentNpcLine()
    {
        DialogueDataNPC data = currentData;

        if (npcNameText != null)
        {
            npcNameText.text = data.npcName.GetLocalizedString();
        }

        UpdateDialogueText();
        PlayCurrentLineAudio();
    }

    private void ShowPlayerResponse(PlayerResponse response)
    {
        isShowingPlayerResponse = true;

        if (npcNameText != null)
        {
            npcNameText.text = response.playerName.GetLocalizedString();
        }

        if (dialogueText != null)
        {
            if (enableTextShake)
            {
                StopAllCoroutines();
            }

            if (typewriterCoroutine != null)
            {
                StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = null;
                ResetVisibleCharacters();
            }

            string playerText = response.playerText.GetLocalizedString();

            if (response.duration > 0f)
            {
                BeginTypingSound(PlayerTypingSound, null);
                typewriterCoroutine = StartCoroutine(TypeLine(playerText, response.duration));
            }
            else
            {
                dialogueText.text = playerText;
                isTyping = false;
            }

            if (enableTextShake && isActiveAndEnabled)
            {
                StartCoroutine(ShakeText());
            }
        }

        SoundManager.PlaySound(response.voiceSound);
    }

    public void StartDefaultDialogue()
    {
        StartDialogue(startDialogueIndex);
    }

    public void ShowDialogue()
    {
        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(true);
        }
    }

    public void HideDialogue()
    {
        bool wasActive = isDialogueActive;

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }

        isDialogueActive = false;
        currentDialogueIndex = -1;
        currentNpcLineIndex = 0;
        isShowingPlayerResponse = false;
        currentData = null;
        currentNode = null;
        pendingChoice = null;
        currentNpcVoice = null;
        HideChoices();
        StopTypingSound();

        if (currentActor != null)
            currentActor.EndDialogue();
        currentActor = null;

        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
            ResetVisibleCharacters();
        }

        isTyping = false;

        SoundManager.StopSound(currentDialogueSound);

        if (playerController != null)
        {
            playerController.SetMovementEnabled(true);
            playerController.SetCameraMovementEnabled(true);
        }

        if (wasActive)
        {
            DialogueEnded?.Invoke();
            // Флаги и встречи за разговор пишем на диск одним разом
            DialogueProgress.Flush();
        }
    }

    private void UpdateDialogueText()
    {
        if (!isDialogueActive || currentData == null)
            return;

        DialogueDataNPC data = currentData;
        if (data == null || data.lines == null || data.lines.Length == 0)
            return;

        currentNpcLineIndex = Mathf.Clamp(currentNpcLineIndex, 0, data.lines.Length - 1);

        if (dialogueText != null)
        {
            if (enableTextShake)
            {
                StopAllCoroutines();
            }

            if (typewriterCoroutine != null)
            {
                StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = null;
                ResetVisibleCharacters();
            }

            var localizedLine = data.lines[currentNpcLineIndex];
            string lineText = localizedLine.GetLocalizedString();

            float duration = 0f;
            if (data.audioClipPlayDurations != null && currentNpcLineIndex >= 0 && currentNpcLineIndex < data.audioClipPlayDurations.Length)
            {
                duration = data.audioClipPlayDurations[currentNpcLineIndex];
            }

            if (duration <= 0f)
            {
                dialogueText.text = lineText;
                isTyping = false;
            }
            else
            {
                BeginTypingSound(GetNpcTypingSound(), null);
                typewriterCoroutine = StartCoroutine(TypeLine(lineText, duration));
            }

            if (enableTextShake && isActiveAndEnabled)
            {
                StartCoroutine(ShakeText());
            }
        }
    }

    private void CompleteCurrentLineInstantly()
    {
        if (!isDialogueActive || currentData == null)
            return;

        DialogueDataNPC data = currentData;

        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
            ResetVisibleCharacters();
        }

        StopTypingSound();

        if (data.HasNodes)
        {
            if (pendingChoice != null)
            {
                if (dialogueText != null)
                    dialogueText.text = pendingChoice.text.GetLocalizedString();
                isTyping = false;
                return;
            }

            DialogueNodeLine nodeLine = GetCurrentNodeLine();
            if (dialogueText != null && nodeLine != null)
            {
                dialogueText.text = nodeLine.text.GetLocalizedString();
            }
            isTyping = false;
            SoundManager.StopSound(currentDialogueSound);
            return;
        }

        if (dialogueText != null)
        {
            if (isShowingPlayerResponse)
            {
                PlayerResponse response = data.GetPlayerResponseAfter(currentNpcLineIndex);
                if (response != null)
                {
                    dialogueText.text = response.playerText.GetLocalizedString();
                }
            }
            else
            {
                if (data.lines != null && data.lines.Length > 0)
                {
                    currentNpcLineIndex = Mathf.Clamp(currentNpcLineIndex, 0, data.lines.Length - 1);
                    dialogueText.text = data.lines[currentNpcLineIndex].GetLocalizedString();
                }
            }
        }

        isTyping = false;

        if (!isShowingPlayerResponse)
            SoundManager.StopSound(currentDialogueSound);
    }

    private void PlayCurrentLineAudio()
    {
        if (!isDialogueActive || currentData == null)
            return;

        DialogueDataNPC data = currentData;
        if (data == null || data.npcLineSounds == null)
            return;

        if (currentNpcLineIndex >= 0 && currentNpcLineIndex < data.npcLineSounds.Length)
        {
            SoundManager.StopSound(currentDialogueSound);
            currentDialogueSound = data.npcLineSounds[currentNpcLineIndex];
            SoundManager.PlaySound(currentDialogueSound);
        }
    }

    // Печать прервали, показываем текст целиком
    private void ResetVisibleCharacters()
    {
        if (dialogueText != null)
            dialogueText.maxVisibleCharacters = int.MaxValue;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            DialogueProgress.Flush();
    }

    private IEnumerator TypeLine(string line, float duration)
    {
        isTyping = true;

        // Текст задаем целиком и открываем по буквам. Так нет мусора от склейки строк,
        // и теги вроде <color> не показываются посреди печати
        dialogueText.text = line;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();

        TMP_TextInfo textInfo = dialogueText.textInfo;
        int count = textInfo.characterCount;
        var wait = new WaitForSeconds(count > 0 ? duration / count : 0f);

        for (int i = 0; i < count; i++)
        {
            dialogueText.maxVisibleCharacters = i + 1;
            OnLetterTyped(textInfo.characterInfo[i].character);
            yield return wait;
        }

        dialogueText.maxVisibleCharacters = int.MaxValue;
        isTyping = false;
        typewriterCoroutine = null;
        StopTypingSound();

        if (!isShowingPlayerResponse)
            SoundManager.StopSound(currentDialogueSound);
    }

    private IEnumerator ShakeText()
    {
        if (dialogueText == null) yield break;

        RectTransform textRect = dialogueText.rectTransform;
        if (textRect == null) yield break;

        Vector3 originalPos = textRect.localPosition;
        float timer = 0f;

        while (isDialogueActive && dialogueText != null && textRect != null)
        {
            timer += Time.deltaTime * shakeSpeed * 50f;
            float offsetX = (Mathf.PerlinNoise(timer, 0) * 2 - 1) * shakeIntensity;
            float offsetY = (Mathf.PerlinNoise(0, timer) * 2 - 1) * shakeIntensity;

            textRect.localPosition = originalPos + new Vector3(offsetX, offsetY, 0);
            yield return null;
        }

        if (textRect != null)
        {
            textRect.localPosition = originalPos;
        }
    }

    private void TriggerPostDialogueEvents()
    {
        foreach (var unityEvent in postDialogueEvents)
        {
            unityEvent?.Invoke();
        }
    }

    private void FinishDialogue()
    {
        DialogueDataNPC finishedData = currentData;

        TriggerPostDialogueEvents();
        DialogueFinished?.Invoke(finishedData);

        if (!dontHideOnClick)
        {
            HideDialogue();
        }
    }

    private void EnterNode(DialogueNode node)
    {
        HideChoices();
        currentNode = node;
        currentNpcLineIndex = -1;

        if (node == null)
        {
            FinishDialogue();
            return;
        }

        ShowNextNodeLine();
    }

    private void ShowNextNodeLine()
    {
        int next = FindAvailableLine(currentNpcLineIndex + 1);
        if (next < 0)
        {
            ContinueAfterNodeLines();
            return;
        }

        emptyNodeJumps = 0;
        currentNpcLineIndex = next;

        DialogueNodeLine line = currentNode.lines[next];
        DialogueProgress.Apply(line.effects);
        if (currentActor != null)
            currentActor.ApplyLine(line.animationMode, line.animation);
        ShowNodeLine(line);

        // Варианты появятся сами, когда допечатается последняя реплика
        if (FindAvailableLine(next + 1) < 0 && CollectVisibleChoices() > 0)
        {
            pendingChoices = true;
        }
    }

    private void ContinueAfterNodeLines()
    {
        if (CollectVisibleChoices() > 0)
        {
            ShowChoices();
            return;
        }

        // Защита от зацикливания узлов без реплик
        emptyNodeJumps++;
        if (currentData.nodes == null || emptyNodeJumps > currentData.nodes.Length)
        {
            FinishDialogue();
            return;
        }

        if (currentNode.branches != null)
        {
            foreach (var branch in currentNode.branches)
            {
                if (branch != null && DialogueProgress.Check(branch.conditions))
                {
                    EnterNode(currentData.FindNode(branch.targetNodeId));
                    return;
                }
            }
        }

        EnterNode(currentData.FindNode(currentNode.nextNodeId));
    }

    private int FindAvailableLine(int fromIndex)
    {
        if (currentNode == null || currentNode.lines == null)
            return -1;

        for (int i = Mathf.Max(fromIndex, 0); i < currentNode.lines.Length; i++)
        {
            DialogueNodeLine line = currentNode.lines[i];
            if (line != null && DialogueProgress.Check(line.conditions))
                return i;
        }
        return -1;
    }

    private DialogueNodeLine GetCurrentNodeLine()
    {
        if (currentNode == null || currentNode.lines == null)
            return null;

        if (currentNpcLineIndex < 0 || currentNpcLineIndex >= currentNode.lines.Length)
            return null;

        return currentNode.lines[currentNpcLineIndex];
    }

    private void ShowNodeLine(DialogueNodeLine line)
    {
        if (npcNameText != null)
        {
            npcNameText.text = currentData.npcName.GetLocalizedString();
        }

        ShowText(line.text.GetLocalizedString(), line.duration, GetNpcTypingSound(), line.typingClipOverride);

        SoundManager.StopSound(currentDialogueSound);
        if (line.useSound)
        {
            currentDialogueSound = line.sound;
            SoundManager.PlaySound(currentDialogueSound);
        }
    }

    private int CollectVisibleChoices()
    {
        visibleChoices.Clear();

        if (currentNode == null || currentNode.choices == null)
            return 0;

        foreach (var choice in currentNode.choices)
        {
            if (choice != null && DialogueProgress.Check(choice.conditions))
                visibleChoices.Add(choice);
        }
        return visibleChoices.Count;
    }

    private void ShowChoices()
    {
        pendingChoices = false;

        // Флаги могли поменяться, пока печаталась реплика
        if (CollectVisibleChoices() == 0)
        {
            ContinueAfterNodeLines();
            return;
        }

        emptyNodeJumps = 0;

        if (choicesContainer == null || choiceButtonTemplate == null)
        {
            Debug.LogWarning($"[{nameof(DialoguesSystem)}] Choices UI is not assigned, picking the first choice.");
            isShowingChoices = true;
            SelectChoice(0);
            return;
        }

        for (int i = 0; i < visibleChoices.Count; i++)
        {
            if (i >= choiceButtons.Count)
            {
                CreateChoiceButton();
            }

            if (choiceLabels[i] != null)
            {
                choiceLabels[i].text = (i + 1) + ". " + visibleChoices[i].text.GetLocalizedString();
            }
            choiceButtons[i].gameObject.SetActive(true);
        }

        for (int i = visibleChoices.Count; i < choiceButtons.Count; i++)
        {
            choiceButtons[i].gameObject.SetActive(false);
        }

        choicesContainer.gameObject.SetActive(true);
        isShowingChoices = true;
    }

    private void CreateChoiceButton()
    {
        Button button = Instantiate(choiceButtonTemplate, choicesContainer);
        int index = choiceButtons.Count;
        button.onClick.AddListener(() => SelectChoice(index));

        choiceButtons.Add(button);
        choiceLabels.Add(button.GetComponentInChildren<TextMeshProUGUI>(true));
    }

    private void HideChoices()
    {
        isShowingChoices = false;
        pendingChoices = false;

        foreach (var button in choiceButtons)
        {
            if (button != null)
                button.gameObject.SetActive(false);
        }

        if (choicesContainer != null)
            choicesContainer.gameObject.SetActive(false);
    }

    private void SelectChoice(int index)
    {
        if (!isShowingChoices || index < 0 || index >= visibleChoices.Count)
            return;

        DialogueChoice choice = visibleChoices[index];
        choiceFrame = Time.frameCount;

        HideChoices();
        DialogueProgress.Apply(choice.effects);

        if (choice.useSound)
        {
            SoundManager.PlaySound(choice.voiceSound);
        }

        if (choice.showAsLine)
        {
            ShowChoiceLine(choice);
            return;
        }

        EnterNode(currentData.FindNode(choice.targetNodeId));
    }

    // Герой произносит выбранный ответ. Дальше по клику, как с обычной репликой
    private void ShowChoiceLine(DialogueChoice choice)
    {
        pendingChoice = choice;
        isShowingPlayerResponse = true;

        if (npcNameText != null)
        {
            LocalizedString heroName = Settings != null ? Settings.playerName : playerName;
            npcNameText.text = heroName == null || heroName.IsEmpty ? string.Empty : heroName.GetLocalizedString();
        }

        ShowText(choice.text.GetLocalizedString(), choice.duration, PlayerTypingSound, choice.typingClipOverride);
    }

    // Выводит текст сразу или с печатью по буквам и звуком печати
    private void ShowText(string text, float duration, DialogueTypingSound typingSound, AudioClip clipOverride)
    {
        if (dialogueText == null)
            return;

        if (enableTextShake)
        {
            StopAllCoroutines();
        }

        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
            ResetVisibleCharacters();
        }

        StopTypingSound();

        if (duration > 0f && !string.IsNullOrEmpty(text))
        {
            BeginTypingSound(typingSound, clipOverride);
            typewriterCoroutine = StartCoroutine(TypeLine(text, duration));
        }
        else
        {
            dialogueText.text = text;
            isTyping = false;
        }

        if (enableTextShake && isActiveAndEnabled)
        {
            StartCoroutine(ShakeText());
        }
    }

    // ============ Звук печати ============

    private static DialogueSettings Settings
    {
        get { return DialogueSettings.Instance; }
    }

    private DialogueTypingSound PlayerTypingSound
    {
        get { return Settings != null ? Settings.playerTypingSound : playerTypingSound; }
    }

    // Голос персонажа, потом голос разговора, потом базовый звук NPC
    private DialogueTypingSound GetNpcTypingSound()
    {
        if (currentNpcVoice != null && currentNpcVoice.HasClip)
            return currentNpcVoice;
        if (currentData != null && currentData.npcTypingSound != null && currentData.npcTypingSound.HasClip)
            return currentData.npcTypingSound;
        return Settings != null ? Settings.npcTypingSound : defaultNpcTypingSound;
    }

    private void BeginTypingSound(DialogueTypingSound settings, AudioClip clipOverride)
    {
        StopTypingSound();

        if (typingSource == null || settings == null)
            return;

        AudioClip clip = clipOverride != null ? clipOverride : settings.clip;
        if (clip == null)
            return;

        activeTypingSound = settings;
        activeTypingClip = clip;
        typedLetters = 0;

        if (settings.mode == DialogueTypingSoundMode.WhileTyping)
        {
            typingSource.clip = clip;
            typingSource.loop = true;
            typingSource.volume = settings.volume;
            typingSource.pitch = 1f;
            typingSource.Play();
        }
    }

    private void OnLetterTyped(char letter)
    {
        if (activeTypingSound == null || activeTypingSound.mode != DialogueTypingSoundMode.PerLetter)
            return;

        // Пробелы и знаки препинания не озвучиваем
        if (!char.IsLetterOrDigit(letter))
            return;

        int step = Mathf.Max(1, activeTypingSound.lettersPerSound);
        if (typedLetters % step == 0)
        {
            // Новый звук обрывает предыдущий, иначе длинные клипы копятся и звучат после текста
            float variation = activeTypingSound.pitchVariation;
            typingSource.Stop();
            typingSource.clip = activeTypingClip;
            typingSource.loop = false;
            typingSource.volume = activeTypingSound.volume;
            typingSource.pitch = 1f + UnityEngine.Random.Range(-variation, variation);
            typingSource.Play();
        }
        typedLetters++;
    }

    private void StopTypingSound()
    {
        if (typingSource != null && activeTypingSound != null)
        {
            typingSource.Stop();
            typingSource.loop = false;
        }

        activeTypingSound = null;
        activeTypingClip = null;
    }

    public void SetDialogueFlag(string flag)
    {
        DialogueProgress.SetFlag(flag);
    }

    public void RemoveDialogueFlag(string flag)
    {
        DialogueProgress.RemoveFlag(flag);
    }

    public void ResetDialogueProgress()
    {
        DialogueProgress.ResetAll();
    }

    public int GetCurrentDialogueIndex()
    {
        return currentDialogueIndex;
    }

    public int GetCurrentNpcLineIndex()
    {
        return currentNpcLineIndex;
    }

    public string GetCurrentNpcId()
    {
        if (currentData != null)
        {
            return currentData.npcId;
        }
        return string.Empty;
    }

    public bool IsShowingPlayerResponse()
    {
        return isShowingPlayerResponse;
    }

    public bool IsDialogueActive()
    {
        return isDialogueActive;
    }
}
