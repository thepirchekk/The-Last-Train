using UnityEngine;

namespace LastTrain.Config
{
    /// <summary>
    /// Перегон — аналог волны (GDD, раздел 13). Перегон N заканчивается станцией N.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Segment", fileName = "SegmentConfig")]
    public sealed class SegmentConfig : ScriptableObject
    {
        [Header("Описание")]
        [Min(1)] public int index = 1;
        [Tooltip("Этап сложности 1–4: обучение, нарастание, давление, финал")]
        [Range(1, 4)] public int stage = 1;
        [Tooltip("Планируемая длина перегона в метрах (фактическую задаёт сплайн)")]
        [Min(10f)] public float plannedLength = 600f;

        [Header("Монстры")]
        [Tooltip("Тихий перегон: монстров нет, работает только директор ужаса")]
        public bool isQuiet;
        [Min(0)] public int crawlerCount;
        [Min(0)] public int bruteCount;
        [Min(0)] public int maxActive = 2;
        [Min(0f)] public float spawnIntervalMin = 8f;
        [Min(0f)] public float spawnIntervalMax = 14f;
        [Tooltip("Множитель здоровья, скорости и агрессивности монстров")]
        [Min(0.1f)] public float aggressionMultiplier = 1f;

        [Header("Освещение и директор ужаса")]
        [Range(0f, 1f)] public float tunnelLightLevel = 0.3f;
        public bool flickeringLights;
        [Min(0f)] public float scareEventIntervalMin = 10f;
        [Min(0f)] public float scareEventIntervalMax = 20f;

        public int TotalMonsters => isQuiet ? 0 : crawlerCount + bruteCount;
    }
}
