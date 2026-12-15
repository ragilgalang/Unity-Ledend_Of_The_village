using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text speakerText, bodyText;
    [SerializeField] Button[] choiceButtons;
    [SerializeField] PlayerController player;
    [SerializeField] float charDelay = 0.02f;
    [SerializeField] AudioSource musicSource, voiceSource;
    [SerializeField, Range(0f, 1f)] float dialogueMusicVolume = 0.65f;
    [SerializeField, Range(0f, 1f)] float voiceMusicDucking = 0.22f;
    [SerializeField, Range(0f, 1f)] float voiceVolume = 1f;
    [SerializeField, Min(0f)] float musicFadeSeconds = 0.7f;

    DialogueData current;
    int index, startFrame;
    bool active, typing, choicesShown, voicePlaying;
    Action onFinish;
    Coroutine typeRoutine, musicFadeRoutine;
    static readonly Dictionary<DialogueData.MusicMood, AudioClip> MusicClips =
        new Dictionary<DialogueData.MusicMood, AudioClip>();

    public bool IsActive => active;

    void Awake()
    {
        Instance = this;
        EnsureUIReferences();
        EnsureAudioSources();
        if (panel) panel.SetActive(false);
        HideChoices();
    }

    void EnsureAudioSources()
    {
        musicSource = EnsureAudioSource(musicSource, "DialogueMusic", true);
        voiceSource = EnsureAudioSource(voiceSource, "DialogueVoice", false);
    }

    AudioSource EnsureAudioSource(AudioSource source, string sourceName, bool loop)
    {
        if (source == null)
        {
            var sourceObject = new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);
            source = sourceObject.AddComponent<AudioSource>();
        }

        source.playOnAwake = false;
        source.mute = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        source.priority = 48;
        source.ignoreListenerPause = true;
        return source;
    }

    void EnsureUIReferences()
    {
        if (panel == null)
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length && panel == null; i++)
            {
                Transform found = FindChildRecursive(canvases[i].transform, "DialoguePanel");
                if (found != null) panel = found.gameObject;
            }
        }

        if (panel != null)
        {
            if (speakerText == null)
            {
                Transform sp = FindChildRecursive(panel.transform, "SpeakerName")
                            ?? FindChildRecursive(panel.transform, "SpeakerText");
                if (sp != null) speakerText = sp.GetComponent<TMP_Text>();
            }
            if (bodyText == null)
            {
                Transform bd = FindChildRecursive(panel.transform, "DialogueText")
                            ?? FindChildRecursive(panel.transform, "BodyText");
                if (bd != null) bodyText = bd.GetComponent<TMP_Text>();
            }
            if (speakerText == null || bodyText == null)
            {
                var texts = panel.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (speakerText == null && texts[i] != bodyText)
                        speakerText = texts[i];
                    else if (bodyText == null && texts[i] != speakerText)
                        bodyText = texts[i];
                }
            }
        }
    }

    static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindChildRecursive(root.GetChild(i), targetName);
            if (f != null) return f;
        }
        return null;
    }

    public void Play(DialogueData data, Action finished = null)
    {
        if (active || data == null || data.lines == null || data.lines.Length == 0) return;
        EnsureUIReferences();
        if (!player) player = FindFirstObjectByType<PlayerController>();
        onFinish = finished;
        active = true;
        if (player) player.inputLocked = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (panel) panel.SetActive(true);
        Begin(data);
    }

    void Begin(DialogueData data)
    {
        if (data == null || data.lines == null || data.lines.Length == 0)
        {
            End();
            return;
        }
        current = data;
        SetMusic(data.musicMood);
        index = 0;
        startFrame = Time.frameCount;   // cegah klik yang sama langsung melewati baris
        HideChoices();
        ShowLine();
    }

    void ShowLine()
    {
        if (current == null || current.lines == null || index < 0 || index >= current.lines.Length)
        {
            End();
            return;
        }
        var line = current.lines[index];
        if (speakerText) speakerText.text = line != null && !string.IsNullOrEmpty(line.speaker) ? line.speaker : "Warga Desa";
        if (voiceSource)
        {
            voiceSource.Stop();
            voicePlaying = line != null && line.voiceClip;
            if (voicePlaying)
            {
                voiceSource.PlayOneShot(line.voiceClip, voiceVolume);
                FadeDialogueMusic(dialogueMusicVolume * voiceMusicDucking);
            }
            else
            {
                FadeDialogueMusic(dialogueMusicVolume);
            }
        }
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(Type(line != null && line.text != null ? line.text : ""));
    }

    void SetMusic(DialogueData.MusicMood mood)
    {
        if (!musicSource) return;

        if (!MusicClips.TryGetValue(mood, out var clip) || !clip)
        {
            clip = CreateMusicClip(mood);
            MusicClips[mood] = clip;
        }

        if (musicSource.clip != clip)
        {
            musicSource.Stop();
            musicSource.clip = clip;
            musicSource.volume = 0f;
            musicSource.Play();
        }

        if (musicFadeRoutine != null) StopCoroutine(musicFadeRoutine);
        musicFadeRoutine = StartCoroutine(FadeMusic(dialogueMusicVolume, false));
        if (MusicManager.Instance) MusicManager.Instance.SetDialogueActive(true);
    }

    IEnumerator FadeMusic(float target, bool stopAtEnd)
    {
        if (!musicSource) yield break;

        float start = musicSource.volume;
        float elapsed = 0f;
        while (elapsed < musicFadeSeconds)
        {
            if (!musicSource) { musicFadeRoutine = null; yield break; }
            elapsed += Time.unscaledDeltaTime;
            float t = musicFadeSeconds > 0f ? Mathf.Clamp01(elapsed / musicFadeSeconds) : 1f;
            musicSource.volume = Mathf.Lerp(start, target, t);
            yield return null;
        }

        if (!musicSource) { musicFadeRoutine = null; yield break; }
        musicSource.volume = target;
        if (stopAtEnd) musicSource.Stop();
        musicFadeRoutine = null;
    }

    void FadeDialogueMusic(float target)
    {
        if (!musicSource) return;
        if (musicFadeRoutine != null) StopCoroutine(musicFadeRoutine);
        musicFadeRoutine = StartCoroutine(FadeMusic(target, false));
    }

    static AudioClip CreateMusicClip(DialogueData.MusicMood mood)
    {
        const int sampleRate = 22050;
        const float beatsPerMinute = 80f;
        const int beatsPerLoop = 16;
        float duration = beatsPerLoop * 60f / beatsPerMinute;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        var samples = new float[sampleCount];

        int[] roots;
        int[] chordThirds;
        switch (mood)
        {
            case DialogueData.MusicMood.VillageWarning:
                roots = new[] { 5, 1, -4, 3 };
                chordThirds = new[] { 3, 4, 4, 4 };
                break;
            case DialogueData.MusicMood.Blacksmith:
                roots = new[] { -5, 3, -2, 5 };
                chordThirds = new[] { 3, 4, 4, 4 };
                break;
            case DialogueData.MusicMood.Gathering:
            case DialogueData.MusicMood.Default:
            default:
                roots = new[] { -2, 5, -5, 3 };
                chordThirds = new[] { 4, 4, 3, 4 };
                break;
        }

        int[] intervals = new int[3];
        int previousBar = -1;
        float rootFrequency = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float beat = time * beatsPerMinute / 60f;
            int bar = Mathf.Min((int)(beat / 4f), 3);
            if (bar != previousBar)
            {
                rootFrequency = 220f * Mathf.Pow(2f, roots[bar] / 12f);
                intervals[0] = 0;
                intervals[1] = chordThirds[bar];
                intervals[2] = 7;
                previousBar = bar;
            }

            float value = 0f;
            for (int note = 0; note < intervals.Length; note++)
            {
                float frequency = rootFrequency * Mathf.Pow(2f, intervals[note] / 12f);
                float phase = 2f * Mathf.PI * frequency * time;
                value += Mathf.Sin(phase) * 0.06f;
                value += Mathf.Sin(phase * 2f) * 0.009f;
            }

            value += Mathf.Sin(2f * Mathf.PI * rootFrequency * 0.5f * time) * 0.075f;

            int beatIndex = Mathf.FloorToInt(beat);
            if (beatIndex % 2 == 0)
            {
                float noteTime = (beat - beatIndex) * 60f / beatsPerMinute;
                int melodyInterval = intervals[(beatIndex / 2 + bar) % intervals.Length] + 12;
                float melodyFrequency = rootFrequency * Mathf.Pow(2f, melodyInterval / 12f);
                value += Mathf.Sin(2f * Mathf.PI * melodyFrequency * noteTime) *
                         Mathf.Exp(-3.5f * noteTime) * 0.09f;
            }

            float edgeFade = Mathf.Clamp01(Mathf.Min(time / 0.15f, (duration - time) / 0.15f));
            samples[i] = value * Mathf.Clamp01(edgeFade);
        }

        var clip = AudioClip.Create("Dialogue_" + mood, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    IEnumerator Type(string text)
    {
        typing = true;
        if (bodyText)
        {
            bodyText.text = text;
            for (int i = 0; i <= text.Length; i++)
            {
                bodyText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(charDelay);
            }
        }
        typing = false;
    }

    void Update()
    {
        if (active && voicePlaying && (!voiceSource || !voiceSource.isPlaying))
        {
            voicePlaying = false;
            FadeDialogueMusic(dialogueMusicVolume);
        }

        if (!active || choicesShown || Time.frameCount == startFrame) return;

        var kb = Keyboard.current;
        var ms = Mouse.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            typing = false;
            End();
            return;
        }

        bool advance = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                    || (ms != null && ms.leftButton.wasPressedThisFrame);
        if (!advance) return;

        if (typing)
        {
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            if (bodyText) bodyText.maxVisibleCharacters = int.MaxValue;
            typing = false;
            return;
        }

        index++;
        if (current != null && current.lines != null && index < current.lines.Length) { ShowLine(); return; }
        if (current != null && current.choices != null && current.choices.Length > 0 && choiceButtons != null && choiceButtons.Length > 0)
        {
            ShowChoices();
            return;
        }
        End();
    }

    void ShowChoices()
    {
        if (choiceButtons == null || choiceButtons.Length == 0)
        {
            End();
            return;
        }
        choicesShown = true;
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            if (!choiceButtons[i]) continue;
            bool has = i < current.choices.Length;
            choiceButtons[i].gameObject.SetActive(has);
            if (!has) continue;

            var c = current.choices[i];
            var btnTxt = choiceButtons[i].GetComponentInChildren<TMP_Text>();
            if (btnTxt) btnTxt.text = c.text;
            choiceButtons[i].onClick.RemoveAllListeners();
            choiceButtons[i].onClick.AddListener(() =>
            {
                HideChoices();
                if (c.next) Begin(c.next); else End();
            });
        }
    }

    void HideChoices()
    {
        choicesShown = false;
        if (choiceButtons == null) return;
        foreach (var b in choiceButtons) if (b) b.gameObject.SetActive(false);
    }

    void End()
    {
        active = false;
        voicePlaying = false;
        if (voiceSource) voiceSource.Stop();
        if (MusicManager.Instance) MusicManager.Instance.SetDialogueActive(false);
        if (musicFadeRoutine != null) StopCoroutine(musicFadeRoutine);
        musicFadeRoutine = StartCoroutine(FadeMusic(0f, true));
        if (panel) panel.SetActive(false);
        if (player) player.inputLocked = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        var cb = onFinish;
        onFinish = null;
        cb?.Invoke();
    }
}

