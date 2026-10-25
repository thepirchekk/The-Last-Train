using UnityEngine;

namespace LastTrain.Config
{
    public enum MonsterKind
    {
        Crawler,
        Brute
    }

    /// <summary>
    /// Параметры монстра (GDD, разделы 11–12). Ползун и Громила — разные ассеты одного типа.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Monster", fileName = "MonsterConfig")]
    public sealed class MonsterConfig : ScriptableObject
    {
        public MonsterKind kind;
        public string displayName = "Ползун";

        [Header("Базовые параметры")]
        [Min(1f)] public float maxHealth = 1f;
        [Min(0f)] public float moveSpeed = 8f;
        [Tooltip("Время реакции перед атакой, с")]
        [Min(0f)] public float reactionTime = 1.5f;
        [Tooltip("Сигнал до атаки: шорох и тень у Ползуна, силуэт и рёв у Громилы, с")]
        [Min(0f)] public float warningLeadTime = 2f;
        [Tooltip("Частота принятия решений ИИ, Гц (движение обновляется чаще)")]
        [Min(1f)] public float thinkRate = 5f;

        [Header("Ползун: крыша")]
        [Min(0f)] public float roofDamagePerSecond = 1f;
        [Tooltip("Через сколько секунд на крыше Ползун пробивает крышу или стекло")]
        [Min(0f)] public float breachDelay = 10f;
        [Min(0f)] public float breachDamage = 15f;
        [Min(0f)] public float landingDamage = 2f;
        [Min(0f)] public float roofCrawlSpeed = 1.2f;

        [Header("Громила: пути")]
        [Min(0f)] public float ramDamage = 35f;
        [Tooltip("Дистанция, на которой Громила делает шаг навстречу поезду, м")]
        [Min(0f)] public float chargeDistance = 40f;
        [Tooltip("Резкое снижение скорости поезда при таране, доля")]
        [Range(0f, 1f)] public float ramSpeedLoss = 0.7f;

        [Header("Звук")]
        public AudioClip[] warningClips;
        public AudioClip[] attackClips;
        public AudioClip[] movementClips;
        public AudioClip deathClip;
    }
}
