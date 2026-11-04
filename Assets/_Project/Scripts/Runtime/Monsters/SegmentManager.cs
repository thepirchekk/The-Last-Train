using System;
using System.Collections.Generic;
using LastTrain.Config;
using LastTrain.Pooling;
using LastTrain.Train;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Перегоны как волны (GDD, раздел 13): перегон начинается, когда поезд тронулся из депо или со станции,
    /// и заканчивается прибытием. Состав, лимит активных и агрессивность — из SegmentConfig перегона.
    /// При прибытии монстры не на крыше убираются, поэтому между перегонами они не копятся.
    /// </summary>
    public sealed class SegmentManager : MonoBehaviour
    {
        [SerializeField] RouteManager route;
        [SerializeField] TrainController train;
        [SerializeField] CrawlerSpawner crawlers;
        [SerializeField] GameObjectPool brutePool;
        [SerializeField] MonsterConfig bruteConfig;

        [Header("Громила")]
        [Tooltip("На каком расстоянии впереди поезда Громила выходит на пути, м")]
        [SerializeField, Min(30f)] float bruteMinAhead = 110f;
        [SerializeField, Min(30f)] float bruteMaxAhead = 150f;
        [Tooltip("Новая Громила не раньше, чем через столько секунд после предыдущей, и только когда предыдущая ушла")]
        [SerializeField, Min(0f)] float bruteMinInterval = 40f;

        [Header("Перегон")]
        [Tooltip("Последние метры перегона перед залом станции без новых монстров")]
        [SerializeField, Min(0f)] float stationClearance = 140f;
        [Tooltip("Первые метры после отправления без монстров")]
        [SerializeField, Min(0f)] float departureGrace = 40f;

        [Header("Нападение на стоянке")]
        [SerializeField, Range(0f, 1f)] float stationAmbushChance = 0.5f;
        [SerializeField, Min(0f)] float stationAmbushDelay = 4f;

        readonly List<SegmentPlan.Entry> _plan = new();
        readonly List<MonsterController> _buffer = new();
        System.Random _random = new(1);
        MonsterContext _context;
        int _next;
        int _startedLeg = -1;
        float _lastSpawnTime = -999f;
        float _lastBruteTime = -999f;
        float _ambushAt = -1f;

        public int LegIndex { get; private set; } = -1;
        public SegmentConfig Current { get; private set; }
        public bool SegmentActive { get; private set; }
        public int Planned => _plan.Count;
        public int SpawnedThisLeg { get; private set; }
        public float LastMonsterTime { get; private set; } = -999f;

        public event Action<int, SegmentConfig> SegmentStarted;
        public event Action<int, SegmentConfig> SegmentEnded;

        void Start()
        {
            _context = MonsterContext.FromTrain(train);
            if (crawlers != null)
                crawlers.AutoSpawn = false;
            if (route != null)
                route.StationArrived += OnStationArrived;
        }

        void OnDestroy()
        {
            if (route != null)
                route.StationArrived -= OnStationArrived;
        }

        /// <summary>Детерминированный план (тесты, воспроизводимые прогоны).</summary>
        public void SetSeed(int seed) => _random = new System.Random(seed);

        /// <summary>Поездка закончилась (поезд разрушен): новых монстров нет, активные убираются без гибели.</summary>
        public void Halt()
        {
            Halted = true;
            SegmentActive = false;
            _ambushAt = -1f;
            _plan.Clear();
            for (var i = MonsterController.Active.Count - 1; i >= 0; i--)
                MonsterController.Active[i].Retire();
        }

        public bool Halted { get; private set; }

        void Update()
        {
            if (route == null || train == null || Halted)
                return;
            if (MonsterController.Active.Count > 0)
                LastMonsterTime = Time.time;

            // Поезд тронулся к следующей станции — начинаем её перегон.
            var approaching = route.Phase is StationPhase.Approaching or StationPhase.Creeping;
            if (approaching && route.CurrentIndex != _startedLeg && train.Speed > 0.5f)
                StartSegment(route.CurrentIndex);

            if (SegmentActive)
                SpawnDue();
            else if (_ambushAt > 0f && Time.time >= _ambushAt)
                SpawnAmbush();
        }

        void StartSegment(int legIndex)
        {
            _startedLeg = legIndex;
            LegIndex = legIndex;
            _ambushAt = -1f;
            var routeConfig = route.Route;
            Current = routeConfig != null && legIndex < routeConfig.LegCount ? routeConfig.GetLeg(legIndex).segment : null;

            var station = route.Current;
            var hallStart = station != null && station.Config != null ? station.StopDistance - station.Config.platformLength : train.Track.Length;
            _plan.Clear();
            _plan.AddRange(SegmentPlan.Build(Current, train.Distance + departureGrace, hallStart - stationClearance, _random));
            _next = 0;
            SpawnedThisLeg = 0;
            SegmentActive = true;
            if (crawlers != null)
                crawlers.AttractionEnabled = Current != null && !Current.isQuiet;
            Debug.Log($"[Segment] Перегон {legIndex + 1}: {(Current == null ? "нет конфига" : Current.isQuiet ? "тихий" : $"Ползунов {Current.crawlerCount}, Громил {Current.bruteCount}")}");
            SegmentStarted?.Invoke(legIndex, Current);
        }

        void SpawnDue()
        {
            if (Current == null || _next >= _plan.Count)
                return;
            var entry = _plan[_next];
            if (train.Distance < entry.TriggerDistance)
                return;
            // Отложенные из-за лимита монстры выходят не пачкой, а с полным интервалом.
            if (MonsterController.Active.Count >= Current.maxActive || Time.time - _lastSpawnTime < Current.spawnIntervalMin)
                return;
            if (entry.Kind == MonsterKind.Brute && !BruteAllowed())
                return;

            var spawned = entry.Kind == MonsterKind.Crawler
                ? crawlers.Spawn(Current.aggressionMultiplier) != null
                : SpawnBrute(Current.aggressionMultiplier) != null;
            // Нет места (близко станция или нет точки спавна) — монстр пропускается, план идёт дальше.
            _next++;
            if (!spawned)
                return;
            _lastSpawnTime = Time.time;
            if (entry.Kind == MonsterKind.Brute)
                _lastBruteTime = Time.time;
            SpawnedThisLeg++;
        }

        /// <summary>Громилы не идут сериями: не чаще bruteMinInterval и никогда двое на путях сразу.</summary>
        bool BruteAllowed()
        {
            if (Time.time - _lastBruteTime < bruteMinInterval)
                return false;
            foreach (var monster in MonsterController.Active)
            {
                if (monster.Kind == MonsterKind.Brute)
                    return false;
            }
            return true;
        }

        /// <summary>Громила выходит на пути впереди поезда, но не ближе зала следующей станции.</summary>
        public MonsterController SpawnBrute(float aggression = 1f)
        {
            if (brutePool == null || bruteConfig == null)
                return null;
            var distance = train.Distance + UnityEngine.Random.Range(bruteMinAhead, bruteMaxAhead);
            var station = route != null ? route.Current : null;
            if (station != null && station.Config != null && distance > station.StopDistance - station.Config.platformLength - 30f)
                return null;
            return SpawnBruteAt(distance, UnityEngine.Random.value < 0.5f ? -2.4f : 2.4f, aggression);
        }

        public MonsterController SpawnBruteAt(float distance, float nicheLateral, float aggression = 1f)
        {
            _context ??= MonsterContext.FromTrain(train);
            var go = brutePool.Get(Vector3.zero, Quaternion.identity);
            var brute = go.GetComponent<MonsterController>();
            // Громила стоит на путях: высота — уровень рельсов, на 0.92 м ниже пола кабины.
            brute.Activate(bruteConfig, _context, distance, nicheLateral, -0.92f, aggression);
            return brute;
        }

        void OnStationArrived(StationController station, bool lateBoarding)
        {
            if (!SegmentActive)
                return;
            SegmentActive = false;

            // Монстры не копятся между перегонами: остаются только сидящие на крыше.
            _buffer.Clear();
            foreach (var monster in MonsterController.Active)
            {
                if (!monster.OnRoof)
                    _buffer.Add(monster);
            }
            foreach (var monster in _buffer)
                monster.Retire();

            // На стоянке Ползун может запрыгнуть на крышу и сорвать посадку (GDD 9.1, 13).
            if (Current != null && !Current.isQuiet && !station.IsFinal && _random.NextDouble() < stationAmbushChance)
                _ambushAt = Time.time + stationAmbushDelay;
            SegmentEnded?.Invoke(LegIndex, Current);
        }

        void SpawnAmbush()
        {
            _ambushAt = -1f;
            if (route.Phase != StationPhase.Boarding || crawlers == null)
                return;
            // Из бокового хода у путевой стены, напротив платформы.
            var side = route.Current != null && route.Current.PlatformSide == DoorSide.Left ? 2.25f : -2.25f;
            crawlers.SpawnAt(train.Distance + 30f, side, 0.9f, Current != null ? Current.aggressionMultiplier : 1f);
        }
    }
}
