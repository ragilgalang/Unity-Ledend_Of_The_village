using System.Text;
using TMPro;
using UnityEngine;

public class QuestHUD : MonoBehaviour
{
    [SerializeField] TMP_Text text;

    RectTransform cachedRt;

    void Start()
    {
        cachedRt = GetComponent<RectTransform>();
        UpdateVerticalOffset();

        if (QuestManager.Instance)
        {
            QuestManager.Instance.OnProgress += Refresh;
            QuestManager.Instance.OnQuestCompleted += _ => Refresh();
        }
        Refresh();
    }

    void Update()
    {
        UpdateVerticalOffset();
    }

    void UpdateVerticalOffset()
    {
        if (cachedRt != null && cachedRt.anchorMin.x > 0.8f && cachedRt.anchorMax.y > 0.8f)
        {
            // Geser teks Quest rapi di bawah Minimap saat Minimap aktif, atau di bawah Hunger saat Minimap dimatikan
            float targetY = EldaraWorldMapUI.IsMinimapVisible ? -324f : -74f;
            if (Mathf.Abs(cachedRt.anchoredPosition.y - targetY) > 0.5f)
                cachedRt.anchoredPosition = new Vector2(cachedRt.anchoredPosition.x, targetY);
        }
    }

    void OnDestroy()
    {
        if (QuestManager.Instance) QuestManager.Instance.OnProgress -= Refresh;
    }

    void Refresh()
    {
        if (!text) return;
        if (!QuestManager.Instance || QuestManager.Instance.Current == null)
        {
            text.text = "";
            return;
        }

        var q = QuestManager.Instance.Current;
        var sb = new StringBuilder(q.title + "\n");
        foreach (var o in q.objectives)
            sb.AppendLine($"- {o.targetId}: {o.current}/{o.requiredAmount}");
        text.text = sb.ToString();
    }
}

