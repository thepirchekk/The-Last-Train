using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Слой между симуляцией и FutuRift V2 (GDD, раздел 16): берёт ускорения из IMotionSource и толчки из TrainImpulses,
    /// сглаживает и ограничивает их через MotionFilter и отправляет в IMotionPlatform.
    /// Возвращает платформу в нейтраль при разрушении поезда, паузе, уходе из поездки и выключении.
    /// Без платформы создаёт MockMotionPlatform, игра от адаптера не зависит.
    /// </summary>
    public sealed class MotionPlatformAdapter : MonoBehaviour
    {
        [SerializeField] MotionConfig config;
        [Tooltip("Компонент, реализующий IMotionSource (TrainMotionSource)")]
        [SerializeField] MonoBehaviour motionSource;
        [Tooltip("Компонент, реализующий IMotionPlatform. Пусто — текущая зарегистрированная платформа или Mock")]
        [SerializeField] MonoBehaviour platformOverride;
        [Tooltip("Необязательно: при разрушении поезда платформа уходит в нейтраль")]
        [SerializeField] TrainHull hull;
        [Tooltip("Нейтраль вне поездки (меню, результаты, загрузка). Выключается для тестовых сцен и стендов")]
        [SerializeField] bool neutralOutsideRun = true;

        MotionFilter _filter;
        IMotionSource _source;
        IMotionPlatform _platform;
        bool _paused;
        bool _wasConnected;

        public IMotionPlatform Platform => _platform;
        public float Pitch => _filter?.Pitch ?? 0f;
        public float Roll => _filter?.Roll ?? 0f;
        public bool NeutralRequested { get; private set; }

        /// <summary>Для тестов и отладки: принудительная нейтраль поверх остальных условий.</summary>
        public bool ForceNeutral { get; set; }

        void Awake()
        {
            if (config == null)
            {
                Debug.LogError("[Motion] Не назначен MotionConfig, адаптер выключен", this);
                enabled = false;
                return;
            }
            _filter = new MotionFilter(config);
            _source = motionSource as IMotionSource;
            if (motionSource != null && _source == null)
                Debug.LogError($"[Motion] {motionSource.name} не реализует IMotionSource", this);
        }

        void OnEnable()
        {
            TrainImpulses.Emitted += OnImpulse;
        }

        void Start()
        {
            ResolvePlatform();
            Debug.Log($"[Motion] Платформа: {_platform.DisplayName}, подключена: {_platform.IsConnected}", this);
        }

        void OnDisable()
        {
            TrainImpulses.Emitted -= OnImpulse;
            // Выгрузка сцены, возврат в меню, выход: платформа не должна остаться наклонённой.
            SendNeutralNow();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused)
                SendNeutralNow();
        }

        void OnApplicationFocus(bool focused)
        {
            // На Quest фокус теряется, когда шлем снимают или открывают системное меню.
            _paused = !focused;
        }

        void OnApplicationQuit()
        {
            SendNeutralNow();
        }

        void ResolvePlatform()
        {
            _platform = platformOverride as IMotionPlatform ?? MotionPlatforms.Current;
            if (_platform == null)
                _platform = gameObject.AddComponent<MockMotionPlatform>();
            _wasConnected = _platform.IsConnected;
        }

        void Update()
        {
            if (_platform == null)
                return;

            var connected = _platform.IsConnected;
            if (!connected)
            {
                // Соединение потеряно: платформа сама уходит в нейтраль, при возврате начинаем плавно с нуля.
                if (_wasConnected)
                    Debug.LogWarning("[Motion] Платформа отключилась", this);
                _wasConnected = false;
                _filter.Reset();
                return;
            }
            if (!_wasConnected)
            {
                Debug.Log("[Motion] Платформа снова подключена", this);
                _filter.Reset();
            }
            _wasConnected = true;

            NeutralRequested = ShouldBeNeutral();
            var dt = Time.unscaledDeltaTime;
            if (NeutralRequested || _source == null)
                _filter.Step(dt, 0f, 0f, true);
            else
                _filter.Step(dt, _source.LongitudinalAcceleration, _source.LateralAcceleration, false);
            _platform.SendAngles(_filter.Pitch, _filter.Roll);
        }

        bool ShouldBeNeutral()
        {
            if (ForceNeutral || _paused || Time.timeScale <= 0f)
                return true;
            if (hull != null && hull.IsDestroyed)
                return true;
            var game = GameManager.Instance;
            if (game == null || !neutralOutsideRun)
                return false;
            return game.State is not (GameState.DepotStartup or GameState.Driving or GameState.StationStop);
        }

        void OnImpulse(ImpulseKind kind, float strength)
        {
            if (_filter == null || NeutralRequested)
                return;
            switch (kind)
            {
                case ImpulseKind.CrawlerLanding:
                case ImpulseKind.CrawlerBreach:
                    _filter.AddImpulse(config.crawlerLandingImpulse * Mathf.Max(strength, 0.5f) / 0.7f, Random.Range(-0.6f, 0.6f));
                    break;
                case ImpulseKind.RoofTremor:
                    _filter.AddImpulse(config.roofTremor, Random.Range(-1f, 1f));
                    break;
                case ImpulseKind.BruteImpact:
                    _filter.AddImpulse(config.bruteImpactImpulse, Random.Range(-0.25f, 0.25f));
                    break;
                case ImpulseKind.EmergencyBrake:
                    _filter.AddImpulse(config.emergencyBrakeImpulse, 0f);
                    break;
            }
        }

        void SendNeutralNow()
        {
            _filter?.Reset();
            // Компонент платформы мог уже уничтожиться вместе со сценой.
            if (_platform is Object unityObject && unityObject == null)
                return;
            _platform?.Neutral();
        }
    }
}
