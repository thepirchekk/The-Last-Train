using LastTrain.Config;
using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Поезд на сплайне маршрута: читает рукоятку, считает скорость (TrainDynamics) и ставит объект поезда на путь.
    /// Игрок — дочерний объект поезда, поэтому камера движется только вместе с вагоном, без отдельной тряски.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TrainController : MonoBehaviour
    {
        [SerializeField] TrainConfig config;
        [SerializeField] SplineTrack track;
        [Tooltip("Компонент, реализующий IThrottleInput (ThrottleLeverController)")]
        [SerializeField] MonoBehaviour throttleSource;
        [SerializeField] TractionInterlock tractionInterlock;
        [SerializeField, Min(0f)] float startDistance = 2f;
        [Tooltip("Запас до конца пути, в котором поезд гарантированно останавливается")]
        [SerializeField, Min(0f)] float endOfTrackMargin = 8f;

        TrainDynamics _dynamics;
        IThrottleInput _throttle;

        public TrainConfig Config => config;
        public SplineTrack Track => track;
        public float Speed => _dynamics?.Speed ?? 0f;
        public float SpeedKmh => Speed * 3.6f;
        public float Acceleration => _dynamics?.Acceleration ?? 0f;
        public float Distance { get; private set; }
        public float RemainingDistance => track != null ? track.Length - Distance : 0f;
        public int Notch => _throttle?.Notch ?? ThrottleNotch.Neutral;
        public bool DeadmanBraking => _throttle != null && _throttle.DeadmanActive;
        public bool ProtectionBraking { get; private set; }
        public bool TractionAllowed => tractionInterlock == null || tractionInterlock.IsTractionAllowed;
        public bool IsStopped => Speed <= 0.01f;
        public TractionInterlock Interlock => tractionInterlock;

        /// <summary>Ограничение скорости, м/с (подъезд малым ходом). PositiveInfinity — без ограничения.</summary>
        public float SpeedLimit { get; set; } = float.PositiveInfinity;

        /// <summary>Принудительное экстренное торможение (поезд разрушен).</summary>
        public bool ForceBrake { get; set; }

        /// <summary>Точка пути, которую поезд не должен проехать (станция). PositiveInfinity — только конец пути.</summary>
        public float StopLimitDistance { get; set; } = float.PositiveInfinity;

        float ProtectionLimit => Mathf.Min(track.Length - endOfTrackMargin, StopLimitDistance);

        void Awake()
        {
            _dynamics = new TrainDynamics(config);
            _throttle = throttleSource as IThrottleInput;
            if (throttleSource != null && _throttle == null)
                Debug.LogError($"[Train] {throttleSource.name} не реализует IThrottleInput", this);
        }

        void Start()
        {
            Distance = Mathf.Clamp(startDistance, 0f, track.Length);
            SnapToTrack();
        }

        /// <summary>Подмена источника команд (отладка, тесты).</summary>
        public void SetThrottle(IThrottleInput throttle)
        {
            _throttle = throttle;
        }

        void Update()
        {
            if (track == null || config == null)
                return;

            var dt = Time.deltaTime;
            // Защита точки остановки (конец пути или станция): если экстренным торможением уже еле успеваем — тормозим.
            // Срабатывание фиксируется до полной остановки и перевода рукоятки в нейтраль или торможение.
            var gapToLimit = ProtectionLimit - Distance;
            if (Speed > 0.01f && gapToLimit <= ProtectionStoppingDistance())
                ProtectionBraking = true;
            else if (ProtectionBraking && IsStopped && Notch <= ThrottleNotch.Neutral && gapToLimit > 0.25f)
                ProtectionBraking = false;

            var command = new TrainCommand
            {
                notch = Notch,
                tractionAllowed = TractionAllowed,
                deadmanBrake = DeadmanBraking,
                protectionBrake = ProtectionBraking || ForceBrake,
                speedLimit = float.IsPositiveInfinity(SpeedLimit) ? null : SpeedLimit
            };
            _dynamics.Step(dt, command);

            Distance += Speed * dt;
            if (Distance >= track.Length)
            {
                Distance = track.Length;
                _dynamics.Reset();
            }
            SnapToTrack();
        }

        /// <summary>Путь экстренной остановки с учётом времени нарастания торможения (ограничение рывка).</summary>
        float ProtectionStoppingDistance()
        {
            var rampTime = config.emergencyDeceleration / (config.maxJerk * config.emergencyJerkMultiplier);
            return _dynamics.StoppingDistance(config.emergencyDeceleration) + Speed * rampTime;
        }

        void SnapToTrack()
        {
            var pose = track.EvaluatePose(Distance);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        /// <summary>Удар (таран Громилы): поезд резко теряет долю скорости.</summary>
        public void ApplyImpact(float speedLossFraction)
        {
            _dynamics.Reset(Speed * (1f - Mathf.Clamp01(speedLossFraction)));
        }

        /// <summary>Поставить поезд в точку пути (новая поездка, станции).</summary>
        public void Teleport(float distance, float speed = 0f)
        {
            Distance = Mathf.Clamp(distance, 0f, track.Length);
            _dynamics.Reset(speed);
            SnapToTrack();
        }
    }
}
