using System;
using System.Collections;
using LastTrain.Cockpit;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.World;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Прочность поезда (GDD, раздел 14). При нуле поезд теряет ход и тормозит, свет мигает и гаснет,
    /// пульт и рукоятка перестают работать, игра переходит в TrainDestroyed. Респавна нет.
    /// На станциях прочность частично восстанавливается (TrainConfig.stationRepairFraction).
    /// </summary>
    public sealed class TrainHull : MonoBehaviour
    {
        public const string InterlockReason = "destroyed";

        [SerializeField] HealthComponent health;
        [SerializeField] TrainConfig config;
        [SerializeField] TractionInterlock tractionInterlock;
        [SerializeField] GrabHandle throttleHandle;
        [Tooltip("Свет, который гаснет при разрушении (фары, кабина)")]
        [SerializeField] Light[] lights = Array.Empty<Light>();
        [SerializeField, Min(0f)] float flickerDuration = 1.2f;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip destroyedClip;

        TrainController _train;
        RouteManager _route;

        public HealthComponent Health => health;
        public bool IsDestroyed => health != null && health.IsDestroyed;

        /// <summary>Поезд разрушен: остановить сегмент, нейтрализовать платформу, показать поражение.</summary>
        public event Action TrainDestroyed;

        void Awake()
        {
            if (health != null && config != null)
                health.Configure(HealthKind.Train, config.maxHull);
        }

        void OnEnable()
        {
            if (health != null)
                health.Destroyed += OnHealthDestroyed;
        }

        void OnDisable()
        {
            if (health != null)
                health.Destroyed -= OnHealthDestroyed;
            if (_route != null)
                _route.StationArrived -= OnStationArrived;
        }

        void Start()
        {
            _train = GetComponentInParent<TrainController>();
            // Маршрут — объект сцены, кабина — префаб: подписываемся один раз.
            _route = FindAnyObjectByType<RouteManager>();
            if (_route != null)
                _route.StationArrived += OnStationArrived;
        }

        void OnStationArrived(StationController station, bool lateBoarding) => RepairAtStation();

        public void RepairAtStation()
        {
            if (!IsDestroyed && config != null && config.stationRepairFraction > 0f)
                health.HealFraction(config.stationRepairFraction);
        }

        void OnHealthDestroyed(HealthComponent component, DamageInfo info)
        {
            Debug.Log($"[Train] Поезд разрушен ({info.Type})");
            if (tractionInterlock != null)
                tractionInterlock.SetLock(InterlockReason, true);
            if (_train == null)
                _train = GetComponentInParent<TrainController>();
            if (_train != null)
                _train.ForceBrake = true;

            if (throttleHandle != null)
                throttleHandle.Interactable = false;
            foreach (var button in GetComponentsInChildren<CockpitButton>(true))
                button.Locked = true;

            if (audioSource != null && destroyedClip != null)
                audioSource.PlayOneShot(destroyedClip);
            Haptics.Pulse(HandSide.Left, 1f, 0.5f);
            Haptics.Pulse(HandSide.Right, 1f, 0.5f);
            StartCoroutine(PowerDown());

            var game = GameManager.Instance;
            if (game != null && game.State is GameState.Driving or GameState.StationStop)
                game.TrySetState(GameState.TrainDestroyed);
            TrainDestroyed?.Invoke();
        }

        /// <summary>Свет мигает и гаснет, приборы тухнут.</summary>
        IEnumerator PowerDown()
        {
            var end = Time.time + flickerDuration;
            while (Time.time < end)
            {
                var on = UnityEngine.Random.value > 0.45f;
                foreach (var l in lights)
                {
                    if (l != null)
                        l.enabled = on;
                }
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.04f, 0.15f));
            }

            foreach (var l in lights)
            {
                if (l != null)
                    l.enabled = false;
            }
            foreach (var lamp in GetComponentsInChildren<IndicatorLamp>(true))
                lamp.PowerOff();
            foreach (var gauge in GetComponentsInChildren<BarGauge>(true))
                gauge.PowerOff();
            // Текстовые табло рисуются без освещения и светились бы в тёмной кабине — гасим их.
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                var textRenderer = text.GetComponent<MeshRenderer>();
                if (textRenderer != null)
                    textRenderer.enabled = false;
            }
        }
    }
}
