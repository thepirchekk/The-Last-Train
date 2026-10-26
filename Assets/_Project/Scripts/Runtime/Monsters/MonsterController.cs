using System;
using System.Collections.Generic;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Pooling;
using LastTrain.Tools;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Общий ИИ монстров (GDD, разделы 12 и 20.2): конечный автомат без NavMesh, движение относительно поезда.
    /// Ползун и Громила — разные MonsterConfig; поведение вида — в partial-файлах.
    /// Решения принимаются с частотой thinkRate, движение обновляется каждый кадр.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed partial class MonsterController : MonoBehaviour, IShockable
    {
        static readonly List<MonsterController> ActiveMonsters = new();

        /// <summary>Активные монстры сцены — для индикаторов угроз и менеджера перегонов.</summary>
        public static IReadOnlyList<MonsterController> Active => ActiveMonsters;

        [SerializeField] Transform body;
        [Tooltip("Разовые звуки: удар о крышу, визг, падение")]
        [SerializeField] AudioSource voice;
        [Tooltip("Циклические звуки: шорох при беге, шаги по крыше")]
        [SerializeField] AudioSource loop;
        [SerializeField] AudioClip rustleLoop;
        [SerializeField] AudioClip stepsLoop;
        [SerializeField] AudioClip landClip;
        [SerializeField] AudioClip shriekClip;

        MonsterConfig _config;
        MonsterContext _context;
        HealthComponent _health;
        PooledObject _pooled;
        float _thinkTimer;
        float _aggression = 1f;

        public MonsterConfig Config => _config;
        public MonsterKind Kind => _config != null ? _config.kind : MonsterKind.Crawler;
        public MonsterState State { get; private set; } = MonsterState.Inactive;
        public float StateTime { get; private set; }
        public HealthComponent Health => _health;
        /// <summary>Положение вдоль пути, пока монстр не на поезде.</summary>
        public float TrackDistance { get; private set; }
        public float Lateral { get; private set; }
        public float Height { get; private set; }

        /// <summary>Монстр исчез: погиб (true) или отстал от поезда (false).</summary>
        public event Action<MonsterController, bool> Despawned;

        /// <summary>Громила оглушён гудком — для ScoreManager («побеждено Громил оглушением»).</summary>
        public static event Action<MonsterController> AnyStunned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ActiveMonsters.Clear();
            AnyStunned = null;
        }

        void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _pooled = GetComponent<PooledObject>();
            if (body == null)
                body = transform;
        }

        void OnDisable()
        {
            ActiveMonsters.Remove(this);
            if (_context?.Shock != null)
                _context.Shock.UnregisterRoofOccupant(this);
            if (_context?.Horn != null)
                _context.Horn.UnregisterTarget(this);
        }

        /// <summary>Выпустить монстра (из пула) в точке пути: lateral — от оси пути вбок, height — от уровня пола кабины.</summary>
        public void Activate(MonsterConfig config, MonsterContext context, float trackDistance, float lateral, float height, float aggression = 1f)
        {
            _config = config;
            _context = context;
            _aggression = Mathf.Max(0.1f, aggression);
            _thinkTimer = 0f;
            transform.SetParent(null, true);
            TrackDistance = trackDistance;
            Lateral = lateral;
            Height = height;
            // Здоровье растёт ступенями, а не дробно: иначе 1.15 HP уже требовали второго разряда с 5-го перегона.
            // Ползуну с 1 HP второй разряд нужен только при агрессии от ~1.6 (финальный перегон).
            _health.Configure(HealthKind.Monster, Mathf.Max(config.maxHealth, Mathf.Floor(config.maxHealth * _aggression + 0.4f)));
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            if (!ActiveMonsters.Contains(this))
                ActiveMonsters.Add(this);

            if (config.kind == MonsterKind.Crawler)
            {
                BeginCrawler();
                PlaceOnTrack(Quaternion.identity);
            }
            else
            {
                BeginBrute();
                PlaceOnTrack(FacingTrain);
            }
        }

        /// <summary>Убрать монстра без гибели (конец перегона, новая поездка).</summary>
        public void Retire()
        {
            if (State is not (MonsterState.Inactive or MonsterState.Destroyed))
                Despawn(false);
        }

        void Update()
        {
            if (State is MonsterState.Inactive or MonsterState.Destroyed || _config == null)
                return;

            StateTime += Time.deltaTime;
            _thinkTimer -= Time.deltaTime;
            var think = _thinkTimer <= 0f;
            if (think)
                _thinkTimer = 1f / (_config.thinkRate * Mathf.Sqrt(_aggression));

            if (_config.kind == MonsterKind.Crawler)
                UpdateCrawler(Time.deltaTime, think);
            else
                UpdateBrute(Time.deltaTime, think);
        }

        public void OnShocked()
        {
            if (Kind == MonsterKind.Crawler)
                OnCrawlerShocked();
        }

        void SetState(MonsterState state)
        {
            State = state;
            StateTime = 0f;
        }

        void PlaceOnTrack(Quaternion localFacing)
        {
            var pose = _context.Track.EvaluatePose(TrackDistance);
            transform.SetPositionAndRotation(pose.position + pose.rotation * new Vector3(Lateral, Height, 0f), pose.rotation * localFacing);
        }

        void PlayLoop(AudioClip clip)
        {
            if (loop == null)
                return;
            if (clip == null)
            {
                loop.Stop();
                return;
            }
            if (loop.clip == clip && loop.isPlaying)
                return;
            loop.clip = clip;
            loop.loop = true;
            loop.Play();
        }

        void PlayOneShot(AudioClip clip)
        {
            if (voice != null && clip != null)
                voice.PlayOneShot(clip);
        }

        void Despawn(bool died)
        {
            if (died)
                EffectLibrary.Spawn(EffectLibrary.MonsterDeath, body.position, Quaternion.identity);
            PlayLoop(null);
            ActiveMonsters.Remove(this);
            if (_context?.Shock != null)
                _context.Shock.UnregisterRoofOccupant(this);
            if (_context?.Horn != null)
                _context.Horn.UnregisterTarget(this);
            SetState(MonsterState.Destroyed);
            Despawned?.Invoke(this, died);
            Despawned = null;
            State = MonsterState.Inactive;
            if (_pooled != null)
                _pooled.Release();
            else
                gameObject.SetActive(false);
        }
    }
}
