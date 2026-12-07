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

        readonly List<SegmentPlan.Entry> _plan = new List<SegmentPlan.Entry>();
        readonly List<MonsterController> _buffer = new List<MonsterController>();
        System.Random _random = new System.Random(1);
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
            {
                route.StationArrived += OnStationArrived;
                route.StationSkipped += OnStationSkipped;
            }
        }

        void OnDestroy()
        {
            if (route != null)
            {
                route.StationArrived -= OnStationArrived;
                route.StationSkipped -= OnStationSkipped;
            }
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
            var approaching = route.Phase == StationPhase.Approaching || route.Phase == StationPhase.Creeping;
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
            string description;
            if (Current == null)
                description = "нет конфига";
            else if (Current.isQuiet)
                description = "тихий";
            else
                description = $"Ползунов {Current.crawlerCount}, Громил {Current.bruteCount}";
            Debug.Log($"[Segment] Перегон {legIndex + 1}: {description}");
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

            bool spawned;
            if (entry.Kind == MonsterKind.Crawler)
                spawned = crawlers.Spawn(Current.aggressionMultiplier) != null;
            else
                spawned = SpawnBrute(Current.aggressionMultiplier) != null;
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
            if (_context == null)
                _context = MonsterContext.FromTrain(train);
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
            // Залы станций безопасны от Ползунов: засад во время посадки больше нет.
            _ambushAt = -1f;
            SegmentEnded?.Invoke(LegIndex, Current);
        }

        void OnStationSkipped(StationController station) => OnStationArrived(station, false);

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

namespace LastTrain.Monsters
{
    /// <summary>
    /// План перегона: какие монстры и на какой дистанции пути выпускаются. Монстры распределяются
    /// равномерно по полезной части перегона, Громилы — вразбивку между Ползунами. Без MonoBehaviour — проверяется тестами.
    /// </summary>
    public static class SegmentPlan
    {
        public readonly struct Entry
        {
            public readonly MonsterKind Kind;
            /// <summary>Дистанция поезда по пути, после которой монстр выпускается.</summary>
            public readonly float TriggerDistance;

            public Entry(MonsterKind kind, float triggerDistance)
            {
                Kind = kind;
                TriggerDistance = triggerDistance;
            }
        }

        /// <param name="from">Начало полезной части перегона (поезд уже выехал).</param>
        /// <param name="to">Последняя дистанция поезда, на которой ещё есть смысл выпускать монстров.</param>
        public static List<Entry> Build(SegmentConfig config, float from, float to, System.Random random)
        {
            var result = new List<Entry>();
            if (config == null || config.isQuiet || config.TotalMonsters == 0)
                return result;

            // Громилы раскладываются равномерно между Ползунами, а не перемешиваются случайно:
            // при случайном порядке две Громилы шли подряд. Случайный только сдвиг всей раскладки.
            var total = config.crawlerCount + config.bruteCount;
            var kinds = new List<MonsterKind>();
            for (var i = 0; i < total; i++)
                kinds.Add(MonsterKind.Crawler);
            if (config.bruteCount > 0)
            {
                var gap = (float)total / config.bruteCount;
                var shift = (float)random.NextDouble() * 0.5f + 0.25f;
                for (var k = 0; k < config.bruteCount; k++)
                    kinds[Math.Min(total - 1, (int)((k + shift) * gap))] = MonsterKind.Brute;
            }

            var span = to > from ? to - from : 0f;
            for (var i = 0; i < kinds.Count; i++)
                result.Add(new Entry(kinds[i], from + (i + 0.5f) / kinds.Count * span));
            return result;
        }
    }
}
