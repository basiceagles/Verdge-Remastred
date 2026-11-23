using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Анимации собеседника во время разговора. Клипы играются поверх Animator через Playables,
// поэтому свой AnimatorController для них не нужен
public class DialogueActor : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private float blendTime = 0.2f;

    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private AnimationPlayableOutput output;

    private int activeInput = -1;
    private AnimationClip currentClip;
    // Последний зацикленный клип. К нему возвращаемся после одноразового
    private AnimationClip loopClip;
    private float blendTimer;
    private float outputWeight;
    private bool fadingOut;
    private bool isInDialogue;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void OnDisable()
    {
        isInDialogue = false;
        loopClip = null;
        DestroyGraph();
    }

    public void BeginDialogue(AnimationClip defaultClip)
    {
        isInDialogue = true;
        loopClip = null;

        if (defaultClip != null)
            PlayClip(defaultClip);
    }

    public void ApplyLine(DialogueAnimationMode mode, AnimationClip clip)
    {
        if (!isInDialogue) return;

        if (mode == DialogueAnimationMode.Clip && clip != null)
        {
            PlayClip(clip);
        }
        else if (mode == DialogueAnimationMode.Clear)
        {
            loopClip = null;
            FadeOutToWorld();
        }
    }

    public void EndDialogue()
    {
        isInDialogue = false;
        loopClip = null;
        FadeOutToWorld();
    }

    private void Update()
    {
        if (!graph.IsValid()) return;

        float step = blendTime > 0f ? Time.deltaTime / blendTime : 1f;

        if (blendTimer > 0f)
        {
            blendTimer = Mathf.Max(0f, blendTimer - Time.deltaTime);
            float weight = blendTime > 0f ? 1f - blendTimer / blendTime : 1f;
            mixer.SetInputWeight(activeInput, weight);
            mixer.SetInputWeight(1 - activeInput, 1f - weight);
        }

        outputWeight = Mathf.MoveTowards(outputWeight, fadingOut ? 0f : 1f, step);
        output.SetWeight(outputWeight);

        if (fadingOut && outputWeight <= 0f)
        {
            DestroyGraph();
            return;
        }

        if (!fadingOut && currentClip != null && !currentClip.isLooping)
        {
            Playable playable = mixer.GetInput(activeInput);
            if (playable.IsValid() && playable.GetTime() >= currentClip.length)
            {
                if (loopClip != null)
                    PlayClip(loopClip);
                else
                    FadeOutToWorld();
            }
        }
    }

    private void PlayClip(AnimationClip clip)
    {
        if (animator == null || clip == null) return;

        bool alreadyPlaying = clip == currentClip && clip.isLooping && !fadingOut;
        fadingOut = false;

        if (clip.isLooping)
            loopClip = clip;

        if (alreadyPlaying) return;

        EnsureGraph();

        int next = activeInput == 0 ? 1 : 0;
        ConnectClip(next, clip);

        activeInput = next;
        currentClip = clip;
        blendTimer = blendTime;

        if (blendTime <= 0f)
        {
            mixer.SetInputWeight(activeInput, 1f);
            mixer.SetInputWeight(1 - activeInput, 0f);
        }
    }

    private void ConnectClip(int index, AnimationClip clip)
    {
        Playable old = mixer.GetInput(index);
        if (old.IsValid())
        {
            graph.Disconnect(mixer, index);
            old.Destroy();
        }

        AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
        graph.Connect(playable, 0, mixer, index);
        mixer.SetInputWeight(index, 0f);
    }

    private void FadeOutToWorld()
    {
        if (!graph.IsValid()) return;

        fadingOut = true;
        currentClip = null;
    }

    private void EnsureGraph()
    {
        if (graph.IsValid()) return;

        graph = PlayableGraph.Create(name + "_Dialogue");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        mixer = AnimationMixerPlayable.Create(graph, 2);
        output = AnimationPlayableOutput.Create(graph, "Dialogue", animator);
        output.SetSourcePlayable(mixer);

        outputWeight = 0f;
        output.SetWeight(0f);
        activeInput = -1;

        graph.Play();
    }

    private void DestroyGraph()
    {
        if (graph.IsValid())
            graph.Destroy();

        activeInput = -1;
        currentClip = null;
        blendTimer = 0f;
        outputWeight = 0f;
        fadingOut = false;

        // Без своего контроллера модель сама не вернется в исходную позу
        if (animator != null && animator.runtimeAnimatorController == null)
            animator.Rebind();
    }
}
