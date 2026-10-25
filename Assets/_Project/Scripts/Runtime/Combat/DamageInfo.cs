using UnityEngine;

namespace LastTrain.Combat
{
    public enum DamageType
    {
        Generic,
        /// <summary>Приземление Ползуна на крышу.</summary>
        CrawlerLanding,
        /// <summary>Малый постоянный урон, пока Ползун на крыше.</summary>
        CrawlerRoof,
        /// <summary>Пробитие крыши или стекла Ползуном.</summary>
        CrawlerBreach,
        /// <summary>Таран Громилы.</summary>
        BruteRam,
        /// <summary>Электроразряд по крыше.</summary>
        Shock,
        /// <summary>Отладка и прямое уничтожение.</summary>
        Debug
    }

    public enum HealthKind
    {
        Other,
        Train,
        Monster
    }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly DamageType Type;
        public readonly GameObject Source;
        public readonly Vector3 Point;

        public DamageInfo(float amount, DamageType type, GameObject source = null, Vector3 point = default)
        {
            Amount = amount;
            Type = type;
            Source = source;
            Point = point;
        }
    }

    /// <summary>Всё, что можно повредить и уничтожить (GDD, раздел 14).</summary>
    public interface IDamageable
    {
        bool IsDestroyed { get; }
        void TakeDamage(in DamageInfo info);
    }
}
