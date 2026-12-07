using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Предупреждения кабины (RoadMap, Фаза 16): тикающий сигнал, когда Громила близко на путях,
    /// и аварийный режим при низкой прочности — сирена и красное пульсирующее освещение кабины.
    /// </summary>
    public sealed class CabAlarms : MonoBehaviour
    {
        [SerializeField] TrainHull hull;
        [SerializeField] TrackThreatDisplay trackThreat;
        [SerializeField] AudioSource alarmSource;
        [SerializeField] AudioClip lowHullAlarm;
        [SerializeField] AudioClip proximityTick;
        [SerializeField] Light cabLight;
        [SerializeField, Range(0f, 1f)] float lowHullThreshold = 0.3f;
        [SerializeField, Min(0.1f)] float alarmInterval = 1.6f;
        [Tooltip("Дальность сигнала о Громиле, м")]
        [SerializeField, Min(1f)] float tickRange = 120f;
        [SerializeField] Vector2 tickInterval = new Vector2(0.12f, 0.8f);
        [SerializeField] Color emergencyColor = new Color(1f, 0.12f, 0.08f);
        [SerializeField, Min(0.1f)] float pulseSpeed = 2.2f;

        float _nextAlarm;
        float _nextTick;
        Color _normalColor;
        float _normalIntensity;

        public bool EmergencyActive { get; private set; }
        public int TicksPlayed { get; private set; }

        void Awake()
        {
            if (hull == null)
                hull = GetComponentInParent<TrainHull>();
            if (trackThreat == null)
                trackThreat = GetComponentInChildren<TrackThreatDisplay>(true);
            if (cabLight != null)
            {
                _normalColor = cabLight.color;
                _normalIntensity = cabLight.intensity;
            }
        }

        void Update()
        {
            var destroyed = hull != null && hull.IsDestroyed;
            var fraction = hull != null && hull.Health != null ? hull.Health.Fraction : 1f;
            var emergency = !destroyed && fraction <= lowHullThreshold;
            if (emergency != EmergencyActive)
                SetEmergency(emergency);

            if (destroyed)
                return;

            if (EmergencyActive)
            {
                if (cabLight != null && cabLight.enabled)
                    cabLight.intensity = _normalIntensity * (0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f)));
                if (Time.time >= _nextAlarm)
                {
                    _nextAlarm = Time.time + alarmInterval;
                    Play(lowHullAlarm, 0.5f);
                }
            }

            var distance = trackThreat != null ? trackThreat.NearestDistance : float.PositiveInfinity;
            if (distance <= tickRange && Time.time >= _nextTick)
            {
                // Чем ближе Громила, тем чаще тикает: как парктроник.
                _nextTick = Time.time + Mathf.Lerp(tickInterval.x, tickInterval.y, distance / tickRange);
                Play(proximityTick, 0.6f);
                TicksPlayed++;
            }
        }

        void SetEmergency(bool active)
        {
            EmergencyActive = active;
            _nextAlarm = 0f;
            if (cabLight == null)
                return;
            cabLight.color = active ? emergencyColor : _normalColor;
            cabLight.intensity = _normalIntensity;
        }

        void Play(AudioClip clip, float volume)
        {
            if (alarmSource != null && clip != null)
                alarmSource.PlayOneShot(clip, volume);
        }
    }
}
