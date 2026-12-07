using System;
using UnityEngine;

namespace LastTrain.Combat
{
    /// <summary>
    /// Здоровье поезда и монстров. Событие гибели приходит ровно один раз до ResetHealth;
    /// глобальное AnyDestroyed позволяет ScoreManager и SegmentManager слушать всех без ссылок на объекты.
    /// </summary>
    public sealed class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField] HealthKind kind;
        [SerializeField, Min(1f)] float maxHealth = 100f;
        [SerializeField] bool invulnerable;

        /// <summary>Гибель любого HealthComponent: ScoreManager, SegmentManager, статистика.</summary>
        public static event Action<HealthComponent, DamageInfo> AnyDestroyed;

        public event Action<HealthComponent, DamageInfo> Damaged;
        public event Action<HealthComponent, float> Healed;
        public event Action<HealthComponent, DamageInfo> Destroyed;
        public event Action<HealthComponent> Revived;

        public HealthKind Kind => kind;
        public float MaxHealth => maxHealth;
        public float Current { get; private set; }
        public float Fraction => Current / maxHealth;
        public bool IsDestroyed { get; private set; }
        public DamageInfo LastDamage { get; private set; }

        public bool Invulnerable
        {
            get => invulnerable;
            set => invulnerable = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AnyDestroyed = null;
        }

        void Awake()
        {
            Current = maxHealth;
        }

        /// <summary>Задать параметры из конфига (поезд — TrainConfig.maxHull, монстр — MonsterConfig.maxHealth).</summary>
        public void Configure(HealthKind healthKind, float max)
        {
            kind = healthKind;
            maxHealth = Mathf.Max(1f, max);
            ResetHealth();
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (IsDestroyed || invulnerable || info.Amount <= 0f)
                return;

            LastDamage = info;
            Current = Mathf.Max(0f, Current - info.Amount);
            Damaged?.Invoke(this, info);
            if (Current <= 0f)
                Die(info);
        }

        public void Kill(in DamageInfo info)
        {
            if (IsDestroyed)
                return;
            LastDamage = info;
            Current = 0f;
            Die(info);
        }

        /// <summary>Лечение не воскрешает уничтоженный объект.</summary>
        public void Heal(float amount)
        {
            if (IsDestroyed || amount <= 0f || Current >= maxHealth)
                return;
            var before = Current;
            Current = Mathf.Min(maxHealth, Current + amount);
            Healed?.Invoke(this, Current - before);
        }

        public void HealFraction(float fraction) => Heal(maxHealth * fraction);

        /// <summary>Полное здоровье и снятие гибели (новая поездка, повторное использование из пула).</summary>
        public void ResetHealth()
        {
            var wasDestroyed = IsDestroyed;
            Current = maxHealth;
            IsDestroyed = false;
            if (wasDestroyed)
                Revived?.Invoke(this);
        }

        void Die(in DamageInfo info)
        {
            IsDestroyed = true;
            Destroyed?.Invoke(this, info);
            AnyDestroyed?.Invoke(this, info);
        }
    }
}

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
