using System;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Monsters;
using LastTrain.Passengers;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.World;
using UnityEngine;
using LastTrain.Save;

namespace LastTrain.Score
{
    /// <summary>
    /// Считает статистику поездки по событиям систем и завершает поездку: победа — двери открыты на «Парке культуры»,
    /// поражение — поезд разрушен (перегон останавливается, респавна нет). Лучший результат уходит в SaveService.
    /// </summary>
    public sealed class ScoreManager : MonoBehaviour
    {
        [SerializeField] TrainHull hull;
        [SerializeField] RouteManager route;
        [SerializeField] SegmentManager segments;
        [SerializeField] PassengerSystem passengers;
        [SerializeField] ShockSystem shock;
        [SerializeField] HornSystem horn;
        [Tooltip("Отправлять результат в рекорд. Выключается в тестах, чтобы не трогать настоящее сохранение")]
        [SerializeField] bool submitRecord = true;

        readonly RunStats _stats = new RunStats();
        float _startTime;
        int _lastEffectiveHorn = -1;

        public RunStats Stats => _stats;
        public bool Finished { get; private set; }

        /// <summary>Отправлять ли результат в рекорд; бот баланса и тесты выключают.</summary>
        public bool SubmitRecord
        {
            get => submitRecord;
            set => submitRecord = value;
        }

        /// <summary>Поездка закончилась; статистика окончательная.</summary>
        public event Action<RunStats> RunFinished;

        void Awake()
        {
            // Не через ??=: для ссылок Unity нужна перегруженная проверка на null.
            if (hull == null)
                hull = FindAnyObjectByType<TrainHull>();
            if (route == null)
                route = FindAnyObjectByType<RouteManager>();
            if (segments == null)
                segments = FindAnyObjectByType<SegmentManager>();
            if (passengers == null)
                passengers = FindAnyObjectByType<PassengerSystem>();
            if (shock == null)
                shock = FindAnyObjectByType<ShockSystem>();
            if (horn == null)
                horn = FindAnyObjectByType<HornSystem>();
        }

        void OnEnable()
        {
            HealthComponent.AnyDestroyed += OnAnyDestroyed;
            MonsterController.AnyStunned += OnMonsterStunned;
            if (hull != null)
                hull.TrainDestroyed += OnTrainDestroyed;
            if (route != null)
            {
                route.StationArrived += OnStationArrived;
                route.FinalStationReached += OnFinalStation;
                route.StationSkipped += OnStationSkipped;
            }
            if (shock != null)
                shock.Shocked += OnShocked;
            if (horn != null)
                horn.TargetStunned += OnHornStunned;
        }

        void OnDisable()
        {
            HealthComponent.AnyDestroyed -= OnAnyDestroyed;
            MonsterController.AnyStunned -= OnMonsterStunned;
            if (hull != null)
                hull.TrainDestroyed -= OnTrainDestroyed;
            if (route != null)
            {
                route.StationArrived -= OnStationArrived;
                route.FinalStationReached -= OnFinalStation;
                route.StationSkipped -= OnStationSkipped;
            }
            if (shock != null)
                shock.Shocked -= OnShocked;
            if (horn != null)
                horn.TargetStunned -= OnHornStunned;
        }

        void Start()
        {
            _startTime = Time.time;
        }

        void OnAnyDestroyed(HealthComponent health, DamageInfo info)
        {
            if (Finished || health.Kind != HealthKind.Monster)
                return;
            var monster = health.GetComponentInParent<MonsterController>();
            if (monster != null && monster.Kind == MonsterKind.Crawler)
                _stats.crawlersKilled++;
        }

        void OnMonsterStunned(MonsterController monster)
        {
            if (!Finished && monster.Kind == MonsterKind.Brute)
                _stats.brutesStunned++;
        }

        void OnShocked(int hits)
        {
            if (!Finished && hits > 0)
                _stats.shocksHit++;
        }

        // Один гудок может оглушить несколько целей, но успешным считается один раз.
        void OnHornStunned(IHornTarget _)
        {
            if (Finished || horn == null || horn.TimesSounded == _lastEffectiveHorn)
                return;
            _lastEffectiveHorn = horn.TimesSounded;
            _stats.hornsEffective++;
        }

        void OnStationArrived(StationController station, bool _)
        {
            if (Finished)
                return;
            _stats.stationsReached = route.CurrentIndex + 1;
            _stats.lastStation = station.DisplayName;
        }

        void OnFinalStation(StationController station) => Finish(true);

        void OnStationSkipped(StationController station)
        {
            if (!station.IsFinal || Finished)
                return;
            if (segments != null)
                segments.Halt();
            Finish(false);
        }

        void OnTrainDestroyed()
        {
            if (segments != null)
                segments.Halt();
            Finish(false);
        }

        public void Finish(bool victory)
        {
            if (Finished)
                return;
            Finished = true;
            _stats.victory = victory;
            _stats.timeSeconds = Time.time - _startTime;
            _stats.hullFraction = hull != null && hull.Health != null ? hull.Health.Fraction : 0f;
            _stats.segment = segments != null ? segments.LegIndex + 1 : 0;
            if (shock != null)
                _stats.shocksUsed = shock.ShocksFired;
            if (horn != null)
                _stats.hornsUsed = horn.TimesSounded;
            if (passengers != null)
            {
                // Спасены только доехавшие: при поражении пассажиры на борту не считаются.
                _stats.passengersSaved = victory ? passengers.OnBoard + passengers.TotalDelivered : 0;
                _stats.passengersTotal = passengers.TotalBoarded + passengers.TotalLost;
            }

            var game = GameManager.Instance;
            _stats.newRecord = submitRecord && game != null && game.Save.SubmitRun(_stats.ToRecord());
            Debug.Log($"[Score] Поездка окончена: {(victory ? "победа" : "поражение")}, пассажиров {_stats.passengersSaved}/{_stats.passengersTotal}, " +
                      $"Ползунов {_stats.crawlersKilled}, Громил {_stats.brutesStunned}, время {RunStats.FormatTime(_stats.timeSeconds)}{(_stats.newRecord ? ", новый рекорд" : string.Empty)}");
            RunFinished?.Invoke(_stats);
        }
    }
}

namespace LastTrain.Score
{
    /// <summary>Статистика одной поездки (GDD, раздел 15). Живёт только в сцене поездки, на диск попадает лишь рекорд.</summary>
    [Serializable]
    public sealed class RunStats
    {
        public bool victory;
        /// <summary>Сколько станций пройдено: 0 — не выехал из депо.</summary>
        public int stationsReached;
        public string lastStation = "ДЕПО";
        public int segment;
        public int passengersSaved;
        public int passengersTotal;
        public int crawlersKilled;
        public int brutesStunned;
        public int shocksUsed;
        public int shocksHit;
        public int hornsUsed;
        public int hornsEffective;
        public float timeSeconds;
        public float hullFraction;
        public bool newRecord;

        public BestRunRecord ToRecord() => new BestRunRecord()
        {
            hasRecord = true,
            victory = victory,
            passengersSaved = passengersSaved,
            passengersTotal = passengersTotal,
            hullRemaining = hullFraction,
            runTimeSeconds = timeSeconds,
            stationReached = stationsReached
        };

        public static string FormatTime(float seconds)
        {
            var total = Math.Max(0, (int)seconds);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
