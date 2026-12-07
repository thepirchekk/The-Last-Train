using System;
using System.Collections.Generic;
using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Tools
{
    /// <summary>
    /// Гудок (GDD, раздел 10): звучит, пока кнопку держат и есть воздух. Цель на путях впереди в зоне действия
    /// оглушается после удержания; чем ближе цель, тем быстрее. Громкий гудок с шансом привлекает Ползунов.
    /// </summary>
    public sealed class HornSystem : MonoBehaviour
    {
        [SerializeField] ToolsConfig config;
        [SerializeField] CockpitButton hornButton;
        [Tooltip("Точка и направление гудка: нос поезда, +Z — вперёд по ходу")]
        [SerializeField] Transform emitter;
        [SerializeField] AudioSource hornSource;
        [SerializeField] AudioSource sfxSource;
        [SerializeField] AudioClip emptyClip;
        [SerializeField] BarGauge airGauge;
        [Tooltip("Если гудок молчал дольше, накопленное оглушение целей сбрасывается, с")]
        [SerializeField, Min(0f)] float progressResetDelay = 0.6f;

        readonly List<IHornTarget> _targets = new List<IHornTarget>();
        readonly Dictionary<IHornTarget, float> _progress = new Dictionary<IHornTarget, float>();
        readonly List<IHornTarget> _buffer = new List<IHornTarget>();
        float _silentTime;
        bool _debugHeld;
        bool _exhausted;
        RouteManager _route;

        public float Air { get; private set; }
        public float AirFraction => config != null ? Air / config.hornAirCapacity : 0f;
        public bool IsSounding { get; private set; }
        public int TimesSounded { get; private set; }

        /// <summary>Гудок привлёк Ползуна (заглушка до Фазы 9).</summary>
        public event Action CrawlerAttracted;
        public event Action<IHornTarget> TargetStunned;

        void Awake()
        {
            Air = config != null ? config.hornAirCapacity : 0f;
        }

        void Start()
        {
            _route = FindAnyObjectByType<RouteManager>();
            if (_route != null)
                _route.StationArrived += OnStationArrived;
        }

        void OnDisable()
        {
            if (_route != null)
                _route.StationArrived -= OnStationArrived;
            if (hornSource != null)
                hornSource.Stop();
            IsSounding = false;
        }

        public void RegisterTarget(IHornTarget target)
        {
            if (target != null && !_targets.Contains(target))
                _targets.Add(target);
        }

        public void UnregisterTarget(IHornTarget target)
        {
            _targets.Remove(target);
            _progress.Remove(target);
        }

        /// <summary>Отладка и тесты: удерживать гудок без кнопки.</summary>
        public void SetDebugHeld(bool held) => _debugHeld = held;

        public void Refill()
        {
            Air = config.hornAirCapacity;
        }

        /// <summary>Прогресс оглушения цели 0..1 (для приборов и тестов).</summary>
        public float GetProgress(IHornTarget target)
        {
            if (_progress.TryGetValue(target, out var progress))
                return progress;
            return 0f;
        }

        void OnStationArrived(StationController station, bool lateBoarding)
        {
            if (config.stationRefillsTools && station.Config != null && station.Config.restoresTools)
                Refill();
        }

        void Update()
        {
            if (config == null)
                return;

            var held = _debugHeld || (hornButton != null && hornButton.IsHeld);
            // Опустевший бак не даёт гудку дребезжать: снова загудит только после отпускания кнопки.
            if (!held)
                _exhausted = false;
            var sounding = held && !_exhausted && Air > 0f;
            if (sounding && !IsSounding)
                StartHorn();
            else if (!sounding && IsSounding)
                StopHorn(held);
            IsSounding = sounding;

            if (sounding)
            {
                Air = Mathf.Max(0f, Air - config.hornAirDrainPerSecond * Time.deltaTime);
                if (Air <= 0f)
                    _exhausted = true;
                _silentTime = 0f;
                ApplyToTargets(Time.deltaTime);
            }
            else
            {
                // Компрессор подкачивает воздух, только когда кнопку отпустили.
                if (!held)
                    Air = Mathf.Min(config.hornAirCapacity, Air + config.hornAirRegenPerSecond * Time.deltaTime);
                _silentTime += Time.deltaTime;
                if (_silentTime > progressResetDelay && _progress.Count > 0)
                    _progress.Clear();
            }

            if (airGauge != null)
                airGauge.SetFraction(AirFraction);
        }

        void StartHorn()
        {
            TimesSounded++;
            if (hornSource != null)
                hornSource.Play();
            if (UnityEngine.Random.value < config.crawlerAttractChance)
                CrawlerAttracted?.Invoke();
        }

        void StopHorn(bool stillHeld)
        {
            if (hornSource != null)
                hornSource.Stop();
            // Воздух кончился, а кнопку держат — гудок захлёбывается.
            if (stillHeld && sfxSource != null && emptyClip != null)
                sfxSource.PlayOneShot(emptyClip);
        }

        void ApplyToTargets(float deltaTime)
        {
            var origin = emitter != null ? emitter : transform;
            _buffer.Clear();
            _buffer.AddRange(_targets);
            foreach (var target in _buffer)
            {
                if (!target.CanBeStunned)
                    continue;
                var offset = target.Position - origin.position;
                var distance = offset.magnitude;
                if (distance > config.hornRange || Vector3.Dot(origin.forward, offset) <= 0f)
                    continue;

                var required = Mathf.Lerp(config.hornStunHoldNear, config.hornStunHoldFar, distance / config.hornRange);
                var progress = GetProgress(target) + deltaTime / Mathf.Max(0.05f, required);
                if (progress < 1f)
                {
                    _progress[target] = progress;
                    continue;
                }
                _progress.Remove(target);
                target.Stun(config.bruteStunDuration);
                TargetStunned?.Invoke(target);
            }
        }
    }
}
