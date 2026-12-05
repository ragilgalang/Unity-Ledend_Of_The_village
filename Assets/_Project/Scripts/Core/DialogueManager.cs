using System;
using System.Collections;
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

    DialogueData current;
    int index, startFrame;
    bool active, typing, choicesShown;
    Action onFinish;
    Coroutine typeRoutine;

    public bool IsActive => active;

    void Awake()
    {
        Instance = this;
        EnsureUIReferences();
        if (panel) panel.SetActive(false);
        HideChoices();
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
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(Type(line != null && line.text != null ? line.text : ""));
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
        if (panel) panel.SetActive(false);
        if (player) player.inputLocked = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        var cb = onFinish;
        onFinish = null;
        cb?.Invoke();
    }
}

