using LastTrain.Combat;
using LastTrain.Pooling;
using LastTrain.Tools;
using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Тестовая цель Фаз 7–8 на крыше вагона: разряд наносит урон через HealthComponent, при гибели цель падает
    /// с поезда с эффектом гибели из пула и через несколько секунд возвращается с полным здоровьем.
    /// </summary>
    public sealed class TestRoofTarget : MonoBehaviour, IShockable
    {
        [SerializeField] ShockSystem shock;
        [SerializeField] HealthComponent health;
        [SerializeField] Transform body;
        [SerializeField, Min(0f)] float shockDamage = 1f;
        [SerializeField, Min(0.1f)] float fallDuration = 0.7f;
        [SerializeField, Min(0f)] float respawnDelay = 5f;

        Vector3 _homeLocal;
        float _fallTime = -1f;
        float _respawnAt = -1f;

        public bool OnRoof { get; private set; }
        public int TimesShocked { get; private set; }
        public int Deaths { get; private set; }

        void Awake()
        {
            if (body == null)
                body = transform;
            _homeLocal = body.localPosition;
        }

        void OnEnable()
        {
            if (health != null)
                health.Destroyed += OnDestroyedByDamage;
        }

        void Start()
        {
            if (shock == null)
                shock = FindAnyObjectByType<ShockSystem>();
            Respawn();
        }

        void OnDisable()
        {
            if (health != null)
                health.Destroyed -= OnDestroyedByDamage;
            if (shock != null)
                shock.UnregisterRoofOccupant(this);
        }

        public void OnShocked()
        {
            if (!OnRoof)
                return;
            TimesShocked++;
            if (health != null)
                health.TakeDamage(new DamageInfo(shockDamage, DamageType.Shock, shock != null ? shock.gameObject : null, body.position));
            else
                StartFall();
        }

        void OnDestroyedByDamage(HealthComponent component, DamageInfo info) => StartFall();

        void StartFall()
        {
            Deaths++;
            OnRoof = false;
            shock.UnregisterRoofOccupant(this);
            _fallTime = 0f;
        }

        void Update()
        {
            if (_fallTime >= 0f)
            {
                // Бьётся током, соскальзывает вбок и падает с крыши.
                _fallTime += Time.deltaTime;
                var t = Mathf.Clamp01(_fallTime / fallDuration);
                body.localPosition = _homeLocal + new Vector3(1.8f * t, -2.4f * t * t, 0f) + Random.insideUnitSphere * (0.04f * (1f - t));
                body.localRotation = Quaternion.Euler(0f, 0f, -80f * t);
                if (t >= 1f)
                {
                    _fallTime = -1f;
                    EffectLibrary.Spawn(EffectLibrary.MonsterDeath, body.position, Quaternion.identity);
                    body.gameObject.SetActive(false);
                    _respawnAt = Time.time + respawnDelay;
                }
            }
            else if (_respawnAt > 0f && Time.time >= _respawnAt)
            {
                Respawn();
            }
        }

        void Respawn()
        {
            _respawnAt = -1f;
            body.gameObject.SetActive(true);
            body.localPosition = _homeLocal;
            body.localRotation = Quaternion.identity;
            if (health != null)
                health.ResetHealth();
            OnRoof = true;
            if (shock != null)
                shock.RegisterRoofOccupant(this);
        }
    }
}
