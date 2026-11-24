using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Efek transisi visual gerbang portal antar-scene (Warp Transition Screen).
/// Menghilangkan jeda/freeze kaku saat berpindah antara Desa Eldara, Biome Rimba, dan Biome Goblin.
/// Memberikan respon seketika (0 milidetik) berupa kilatan energi portal magis dan teks lore.
/// </summary>
public class PortalWarpOverlay : MonoBehaviour
{
    public static PortalWarpOverlay Instance { get; private set; }

    private Canvas canvas;
    private CanvasGroup canvasGroup;
    private Image bgDim;
    private Image colorTint;
    private Text titleText;
    private Text subtitleText;
    private Font uiFont;

    public static void ShowWarp(Color portalColor, string portalLabel)
    {
        var inst = EnsureInstance();
        inst.StartWarp(portalColor, portalLabel);
    }

    public static PortalWarpOverlay EnsureInstance()
    {
        if (Instance != null) return Instance;

        var existing = Object.FindFirstObjectByType<PortalWarpOverlay>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("[PortalWarpOverlay]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<PortalWarpOverlay>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        if (canvas == null) BuildUI();
    }

    private void BuildUI()
    {
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!uiFont) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;

        // Jika elemen visual sudah pernah dibuat, hindari duplikasi
        if (bgDim != null && colorTint != null && titleText != null)
        {
            gameObject.SetActive(false);
            return;
        }

        // 1. Background Gelap
        var bgObj = new GameObject("BgDim", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(transform, false);
        bgDim = bgObj.GetComponent<Image>();
        bgDim.color = new Color(0.02f, 0.03f, 0.06f, 0.94f);
        Stretch(bgDim.rectTransform);

        // 2. Lapisan Pijar Warna Portal
        var tintObj = new GameObject("ColorTint", typeof(RectTransform), typeof(Image));
        tintObj.transform.SetParent(transform, false);
        colorTint = tintObj.GetComponent<Image>();
        colorTint.color = new Color(0.6f, 0.2f, 0.9f, 0.35f);
        Stretch(colorTint.rectTransform);

        // 3. Card Tengah Elegan
        var cardObj = new GameObject("WarpCard", typeof(RectTransform));
        cardObj.transform.SetParent(transform, false);
        var cardRt = cardObj.GetComponent<RectTransform>();
        Center(cardRt, new Vector2(850, 260), Vector2.zero);

        // Header
        var header = MakeText("Header", cardObj.transform, "✦   GERBANG DIMENSI   ✦", 22, new Color(0.96f, 0.82f, 0.40f, 1f), FontStyle.Bold);
        Center(header.rectTransform, new Vector2(800, 36), new Vector2(0, 70));
        var sh1 = header.gameObject.AddComponent<Shadow>();
        sh1.effectColor = new Color(0, 0, 0, 0.85f);
        sh1.effectDistance = new Vector2(2, -2);

        // Judul Portal (Besar)
        titleText = MakeText("Title", cardObj.transform, "MEMASUKI DUNIA LAIN...", 42, Color.white, FontStyle.Bold);
        Center(titleText.rectTransform, new Vector2(850, 56), new Vector2(0, 12));
        var sh2 = titleText.gameObject.AddComponent<Shadow>();
        sh2.effectColor = new Color(0, 0, 0, 0.9f);
        sh2.effectDistance = new Vector2(2, -2);

        // Subtitle / Status
        subtitleText = MakeText("Subtitle", cardObj.transform, "Menembus pusaran ruang dan waktu...", 22, new Color(0.88f, 0.88f, 0.88f, 0.85f), FontStyle.Italic);
        Center(subtitleText.rectTransform, new Vector2(800, 32), new Vector2(0, -48));

        gameObject.SetActive(false);
    }

    public void StartWarp(Color color, string label)
    {
        if (canvas == null) BuildUI();

        gameObject.SetActive(true);
        canvasGroup.blocksRaycasts = true;

        if (colorTint != null)
        {
            Color c = color;
            c.a = 0.40f;
            colorTint.color = c;
        }

        if (titleText != null)
        {
            string t = label.ToUpper();
            if (!t.StartsWith("MEMASUKI") && !t.StartsWith("KEMBALI"))
            {
                t = "MEMASUKI " + t;
            }
            titleText.text = t;
        }

        StopAllCoroutines();
        StartCoroutine(FadeInRoutine(0.20f));
    }

    private IEnumerator FadeInRoutine(float duration)
    {
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(timer / duration);
            yield return null;
        }
        if (canvasGroup != null) canvasGroup.alpha = 1f;
    }

    public IEnumerator FadeOutRoutine(float duration)
    {
        float timer = duration;
        while (timer > 0f)
        {
            timer -= Time.unscaledDeltaTime;
            if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(timer / duration);
            yield return null;
        }
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
        gameObject.SetActive(false);
    }

    private Text MakeText(string name, Transform parent, string text, int fontSize, Color col, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = uiFont;
        t.text = text;
        t.fontSize = fontSize;
        t.color = col;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }
}
