using System.Collections;
using System.Collections.Generic;
using System.Text;
using LastTrain.Cockpit;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.Passengers;
using LastTrain.Score;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.World;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Бот-машинист для подбора баланса (RoadMap, Фаза 17): сам проходит запуск, ведёт поезд, встаёт в зону остановки,
    /// ждёт посадку, бьёт разрядом Ползунов на крыше и гудит Громилам. Реакция задаётся задержкой, точность — шансом промаха.
    /// Добавляется на время прогона из редактора; рекорд не записывает. По каждому перегону собирает урон и монстров.
    /// </summary>
    public sealed class BalanceBot : MonoBehaviour
    {
        public sealed class LegReport
        {
            public int leg;
            public string station;
            public float hullStart;
            public float hullEnd;
            public int crawlers;
            public int brutes;
            public float roofDamage;
            public float breachDamage;
            public float landingDamage;
            public float ramDamage;
            public int shocks;
            public int kills;
            public int shocksAtStart;
            public float seconds;
            public bool died;
        }

        [Tooltip("Задержка реакции на Ползуна на крыше и Громилу впереди, с")]
        public float reactionTime = 0.8f;
        [Range(0f, 1f)] public float missChance = 0.15f;
        [Tooltip("Насколько рано бот начинает гудеть Громиле, м")]
        public float hornDistance = 75f;
        public float timeScale = 3f;

        readonly List<LegReport> _legs = new List<LegReport>();
        readonly Dictionary<MonsterController, float> _seenAt = new Dictionary<MonsterController, float>();
        LegReport _current;

        TrainController _train;
        TrainHull _hull;
        RouteManager _route;
        TrainDoors _doors;
        PassengerSystem _passengers;
        ShockSystem _shock;
        HornSystem _horn;
        ThrottleLeverController _lever;
        SegmentManager _segments;
        ScoreManager _score;
        bool _hornHeld;
        float _doorsOpenedAt = -1f;

        public IReadOnlyList<LegReport> Legs => _legs;
        public bool Done { get; private set; }

        void Start()
        {
            _train = FindAnyObjectByType<TrainController>();
            _hull = FindAnyObjectByType<TrainHull>();
            _route = FindAnyObjectByType<RouteManager>();
            _doors = FindAnyObjectByType<TrainDoors>();
            _passengers = FindAnyObjectByType<PassengerSystem>();
            _shock = FindAnyObjectByType<ShockSystem>();
            _horn = FindAnyObjectByType<HornSystem>();
            _lever = FindAnyObjectByType<ThrottleLeverController>();
            _segments = FindAnyObjectByType<SegmentManager>();
            _score = FindAnyObjectByType<ScoreManager>();
            if (_score != null)
            {
                _score.SubmitRecord = false;
                _score.RunFinished += OnRunFinished;
            }
            if (_segments != null)
                _segments.SegmentStarted += OnSegmentStarted;
            if (_route != null)
                _route.StationArrived += OnStationArrived;
            HealthComponent.AnyDestroyed += OnAnyDestroyed;
            Time.timeScale = timeScale;
            StartCoroutine(Startup());
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            HealthComponent.AnyDestroyed -= OnAnyDestroyed;
            if (_hornHeld && _horn != null)
                _horn.SetDebugHeld(false);
            _lever?.SetDebugNotch(null);
        }

        IEnumerator Startup()
        {
            var startup = FindAnyObjectByType<StartupSequenceController>();
            while (startup != null && !startup.IsComplete)
            {
                var button = startup.CurrentButton;
                button.SetSimulatedHeld(true);
                yield return new WaitForSeconds(0.3f);
                button.SetSimulatedHeld(false);
                yield return new WaitForSeconds(0.5f);
            }
        }

        void Update()
        {
            if (Done || _train == null)
                return;
            Drive();
            Fight();
        }

        // ---------- Вождение ----------

        void Drive()
        {
            var station = _route.Current;
            if (station == null || _route.Phase == StationPhase.Completed)
            {
                _lever.SetDebugNotch(-3);
                return;
            }

            if (_route.Phase == StationPhase.Boarding)
            {
                _lever.SetDebugNotch(-2);
                // Посадка закончена — закрываем двери, RouteManager отправит дальше.
                if (_doorsOpenedAt > 0f && Time.time - _doorsOpenedAt > 1.5f && _passengers.WaitingCount == 0 && _passengers.BoardedThisStop >= _passengers.BoardingTarget && !station.IsFinal)
                {
                    _doors.RequestClose(station.PlatformSide);
                    _doorsOpenedAt = -1f;
                }
                return;
            }

            var toStop = _route.DistanceToStop;
            var speed = _train.Speed;
            // Перекат в пределах допуска станции тоже разрешает двери (посадка медленнее).
            if (_train.IsStopped && toStop <= station.Tolerance * 0.8f && toStop >= -station.OverrunAllowance)
            {
                _lever.SetDebugNotch(-2);
                if (_doors.RequestOpen(station.PlatformSide))
                    _doorsOpenedAt = Time.time;
                return;
            }

            // Тормозной путь на B2 (~1 м/с²) с запасом на нарастание замедления.
            var brakingDistance = speed * speed / 1.8f + speed * 1.2f + 3f;
            if (toStop <= 0.5f)
                _lever.SetDebugNotch(-3);
            else if (toStop <= brakingDistance)
                _lever.SetDebugNotch(speed > 1.2f || toStop < 1.5f ? -2 : 1);
            else
                _lever.SetDebugNotch(3);
        }

        // ---------- Бой ----------

        void Fight()
        {
            var now = Time.time;
            var shouldHorn = false;
            foreach (var monster in MonsterController.Active)
            {
                if (!_seenAt.ContainsKey(monster))
                    _seenAt[monster] = now;
                var ready = now - _seenAt[monster] >= reactionTime;
                if (monster.Kind == MonsterKind.Crawler && monster.OnRoof && ready && _shock.CanShock)
                {
                    // Промах — бот «не успел», реакция для этого Ползуна начинается заново.
                    if (Random.value < missChance)
                        _seenAt[monster] = now;
                    else
                        _shock.TryShock(HandSide.Right);
                }
                if (monster.Kind == MonsterKind.Brute && monster.CanBeStunned && ready && monster.GapToTrainNose < hornDistance)
                    shouldHorn = true;
            }
            if (shouldHorn && _horn.AirFraction < 0.05f)
                shouldHorn = false;
            if (shouldHorn != _hornHeld)
            {
                _hornHeld = shouldHorn;
                _horn.SetDebugHeld(shouldHorn);
            }

            // Убираем исчезнувших, чтобы словарь не рос.
            if (_seenAt.Count > MonsterController.Active.Count + 8)
            {
                var stale = new List<MonsterController>();
                foreach (var key in _seenAt.Keys)
                {
                    if (!key.isActiveAndEnabled)
                        stale.Add(key);
                }
                foreach (var key in stale)
                    _seenAt.Remove(key);
            }
        }

        // ---------- Отчёт ----------

        void OnSegmentStarted(int leg, SegmentConfig config)
        {
            _current = new LegReport { leg = leg + 1, hullStart = HullFraction(), seconds = Time.time, shocksAtStart = _shock.ShocksFired };
            _legs.Add(_current);
            _hull.Health.Damaged += OnHullDamaged;
            if (config != null)
            {
                _current.crawlers = config.crawlerCount;
                _current.brutes = config.bruteCount;
            }
        }

        void OnHullDamaged(HealthComponent health, DamageInfo info)
        {
            if (_current == null)
                return;
            switch (info.Type)
            {
                case DamageType.BruteRam:
                    _current.ramDamage += info.Amount;
                    break;
                case DamageType.CrawlerBreach:
                    _current.breachDamage += info.Amount;
                    break;
                case DamageType.CrawlerLanding:
                    _current.landingDamage += info.Amount;
                    break;
                default:
                    _current.roofDamage += info.Amount;
                    break;
            }
        }

        void OnStationArrived(StationController station, bool _)
        {
            CloseLeg(station.DisplayName, false);
        }

        void OnAnyDestroyed(HealthComponent health, DamageInfo info)
        {
            if (health.Kind == HealthKind.Train)
                CloseLeg("—", true);
            else if (health.Kind == HealthKind.Monster && _current != null)
                _current.kills++;
        }

        void CloseLeg(string station, bool died)
        {
            if (_current == null)
                return;
            _hull.Health.Damaged -= OnHullDamaged;
            _current.station = station;
            _current.hullEnd = HullFraction();
            _current.seconds = Time.time - _current.seconds;
            _current.died = died;
            _current.shocks = _shock.ShocksFired - _current.shocksAtStart;
            _current = null;
        }

        void OnRunFinished(RunStats stats)
        {
            Done = true;
            Time.timeScale = 1f;
            if (_hornHeld)
                _horn.SetDebugHeld(false);
            Debug.Log("[Bot]\n" + Report());
        }

        float HullFraction() => _hull != null && _hull.Health != null ? _hull.Health.Fraction : 0f;

        public string Report()
        {
            var text = new StringBuilder();
            foreach (var leg in _legs)
            {
                text.Append("L").Append(leg.leg).Append(' ').Append(leg.station)
                    .Append(" C").Append(leg.crawlers).Append(" B").Append(leg.brutes)
                    .Append(" hull ").Append((leg.hullStart * 100f).ToString("0")).Append("→").Append((leg.hullEnd * 100f).ToString("0"))
                    .Append(" dmg roof ").Append(leg.roofDamage.ToString("0")).Append(" breach ").Append(leg.breachDamage.ToString("0"))
                    .Append(" land ").Append(leg.landingDamage.ToString("0")).Append(" ram ").Append(leg.ramDamage.ToString("0"))
                    .Append(" shocks ").Append(leg.shocks).Append(" kills ").Append(leg.kills)
                    .Append(' ').Append(leg.seconds.ToString("0")).Append('s')
                    .Append(leg.died ? " DIED" : "").Append(" | ");
            }
            return text.ToString();
        }
    }
}
