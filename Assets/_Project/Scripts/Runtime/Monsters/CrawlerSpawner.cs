using System;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Pooling;
using LastTrain.Tools;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Выпуск Ползунов из пула в точках спавна впереди поезда (Фаза 9). Гудок с шансом выпускает ещё одного.
    /// В Фазе 10 состав и интервалы по перегонам задаст SegmentManager через Spawn().
    /// </summary>
    public sealed class CrawlerSpawner : MonoBehaviour
    {
        [SerializeField] TrainController train;
        [SerializeField] GameObjectPool pool;
        [SerializeField] MonsterConfig crawlerConfig;
        [SerializeField] MonsterSpawnPoints spawnPoints;

        [Header("Автоматический выпуск")]
        [Tooltip("Выключить, когда выпуском управляет SegmentManager")]
        [SerializeField] bool autoSpawn = true;
        [SerializeField, Min(0)] int maxActive = 1;
        [SerializeField, Min(1f)] float intervalMin = 14f;
        [SerializeField, Min(1f)] float intervalMax = 24f;
        [Tooltip("Ползуны появляются не раньше этой дистанции пути (депо спокойное)")]
        [SerializeField, Min(0f)] float startAfterDistance = 60f;

        [Header("Где появляются")]
        [SerializeField, Min(5f)] float minAhead = 45f;
        [SerializeField, Min(10f)] float maxAhead = 120f;

        MonsterContext _context;
        HornSystem _horn;
        float _nextSpawnAt;

        public int ActiveCount { get; private set; }
        public int SpawnedTotal { get; private set; }

        public bool AutoSpawn
        {
            get => autoSpawn;
            set => autoSpawn = value;
        }

        /// <summary>Привлекает ли гудок Ползунов (на тихих перегонах выключено).</summary>
        public bool AttractionEnabled { get; set; } = true;

        public event Action<MonsterController> Spawned;

        void Start()
        {
            _context = MonsterContext.FromTrain(train);
            // Гудок — в кабине (префаб), спавнер — в сцене: подписываемся один раз.
            _horn = train.GetComponentInChildren<HornSystem>(true);
            if (_horn != null)
                _horn.CrawlerAttracted += OnCrawlerAttracted;
            ScheduleNext();
        }

        void OnDestroy()
        {
            if (_horn != null)
                _horn.CrawlerAttracted -= OnCrawlerAttracted;
        }

        void Update()
        {
            if (!autoSpawn || Time.time < _nextSpawnAt)
                return;
            ScheduleNext();
            if (ActiveCount < maxActive && CanSpawnNow())
                Spawn();
        }

        bool CanSpawnNow()
        {
            if (train.Distance < startAfterDistance || (_context.Hull != null && _context.Hull.IsDestroyed))
                return false;
            var game = GameManager.Instance;
            return (game == null || game.State == GameState.Driving) && InTunnel(train.Distance)
                && InTunnel(train.Distance - 20f);
        }

        bool InTunnel(float distance) => _context.Tunnel == null || _context.Tunnel.IsTunnel(distance, 3f);

        void OnCrawlerAttracted()
        {
            // Гудок привлекает одного Ползуна сверх обычного лимита.
            if (AttractionEnabled && ActiveCount < maxActive + 1 && CanSpawnNow())
                Spawn();
        }

        /// <summary>Выпустить Ползуна в случайной точке спавна впереди поезда.</summary>
        public MonsterController Spawn(float aggression = 1f)
        {
            if (_context == null)
                _context = MonsterContext.FromTrain(train);
            if (!CanSpawnNow())
                return null;
            if (spawnPoints == null || !spawnPoints.TryFind(train.Distance + minAhead, train.Distance + maxAhead, out var point))
                return null;
            return SpawnAt(point.distance, point.Lateral, point.Height, aggression);
        }

        public MonsterController SpawnAt(float distance, float lateral, float height, float aggression = 1f)
        {
            if (_context == null)
                _context = MonsterContext.FromTrain(train);
            if (!CanSpawnNow() || !InTunnel(distance) || pool == null)
                return null;
            var go = pool.Get(Vector3.zero, Quaternion.identity);
            if (go == null)
                return null;
            var monster = go.GetComponent<MonsterController>();
            monster.Activate(crawlerConfig, _context, distance, lateral, height, aggression);
            monster.Despawned += OnDespawned;
            ActiveCount++;
            SpawnedTotal++;
            Spawned?.Invoke(monster);
            return monster;
        }

        void OnDespawned(MonsterController monster, bool died)
        {
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
        }

        void ScheduleNext()
        {
            _nextSpawnAt = Time.time + UnityEngine.Random.Range(intervalMin, intervalMax);
        }
    }
}
