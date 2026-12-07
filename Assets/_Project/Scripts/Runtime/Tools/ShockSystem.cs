using System;
using System.Collections.Generic;
using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.Train;
using LastTrain.World;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Tools
{
    /// <summary>
    /// Электроразряд по крыше (GDD, раздел 10): батарея зарядов с восстановлением, перезарядка между нажатиями,
    /// отключение тяги после разряда. Поражает всех, кто сидит на крыше; заряд тратится и впустую.
    /// Искры и вспышка — заранее размещённые объекты, без Instantiate/Destroy.
    /// </summary>
    public sealed class ShockSystem : MonoBehaviour
    {
        public const string InterlockReason = "shock";

        [SerializeField] ToolsConfig config;
        [SerializeField] TractionInterlock tractionInterlock;
        [SerializeField] CockpitButton shockButton;

        [Header("Индикаторы")]
        [SerializeField] IndicatorLamp[] chargeLamps = Array.Empty<IndicatorLamp>();
        [SerializeField] IndicatorLamp readyLamp;

        [Header("Эффекты")]
        [SerializeField] ParticleSystem[] sparks = Array.Empty<ParticleSystem>();
        [SerializeField] Light flash;
        [SerializeField, Min(0.01f)] float flashDuration = 0.12f;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip shockClip;
        [SerializeField] AudioClip emptyClip;
        [SerializeField, Range(0f, 1f)] float hapticAmplitude = 1f;
        [SerializeField, Min(0f)] float hapticDuration = 0.3f;

        readonly List<IShockable> _roof = new List<IShockable>();
        readonly List<IShockable> _hitBuffer = new List<IShockable>();
        float _cooldownUntil;
        float _tractionUntil;
        float _flashUntil;
        float _rechargeTimer;
        bool _tractionLocked;
        RouteManager _route;

        public int Charges { get; private set; }
        public int MaxCharges => config != null ? config.shockCharges : 3;
        public float RechargeProgress => config != null && Charges < MaxCharges ? _rechargeTimer / config.shockRechargeTime : 0f;
        public bool OnCooldown => Time.time < _cooldownUntil;
        public bool TractionCut => _tractionLocked;
        public bool CanShock => Charges > 0 && !OnCooldown;
        public int RoofOccupantCount => _roof.Count;
        public int ShocksFired { get; private set; }

        /// <summary>Разряд произошёл; аргумент — сколько целей на крыше поражено.</summary>
        public event Action<int> Shocked;

        void Awake()
        {
            Charges = MaxCharges;
            if (flash != null)
                flash.enabled = false;
        }

        void OnEnable()
        {
            if (shockButton != null)
                shockButton.Pressed += OnButtonPressed;
        }

        void OnDisable()
        {
            if (shockButton != null)
                shockButton.Pressed -= OnButtonPressed;
            if (_route != null)
                _route.StationArrived -= OnStationArrived;
            ReleaseTraction();
        }

        void Start()
        {
            // Маршрут — объект сцены, кабина — префаб: подписываемся один раз.
            _route = FindAnyObjectByType<RouteManager>();
            if (_route != null)
                _route.StationArrived += OnStationArrived;
            RefreshIndicators();
        }

        public void RegisterRoofOccupant(IShockable target)
        {
            if (target != null && !_roof.Contains(target))
                _roof.Add(target);
        }

        public void UnregisterRoofOccupant(IShockable target)
        {
            _roof.Remove(target);
        }

        void OnButtonPressed(CockpitButton button, HandSide hand) => TryShock(hand);

        public bool TryShock(HandSide hand)
        {
            if (Time.timeScale <= 0f || CabScreenMenu.IsOpen || shockButton != null && shockButton.Locked)
                return false;
            if (!CanShock)
            {
                Play(emptyClip);
                return false;
            }

            Charges--;
            ShocksFired++;
            _cooldownUntil = Time.time + config.shockCooldown;
            _tractionUntil = Time.time + config.shockTractionCut;
            if (config.shockTractionCut > 0f && tractionInterlock != null)
            {
                tractionInterlock.SetLock(InterlockReason, true);
                _tractionLocked = true;
            }

            foreach (var spark in sparks)
            {
                if (spark != null)
                    spark.Play(true);
            }
            if (flash != null)
            {
                flash.enabled = true;
                _flashUntil = Time.time + flashDuration;
            }
            Play(shockClip);
            Haptics.Pulse(hand, hapticAmplitude, hapticDuration);
            // Удар тока чувствуется всем вагоном: вторая рука тоже получает толчок.
            Haptics.Pulse(hand == HandSide.Right ? HandSide.Left : HandSide.Right, hapticAmplitude * 0.5f, hapticDuration * 0.6f);

            _hitBuffer.Clear();
            _hitBuffer.AddRange(_roof);
            foreach (var target in _hitBuffer)
                target.OnShocked();

            Shocked?.Invoke(_hitBuffer.Count);
            RefreshIndicators();
            return true;
        }

        /// <summary>Полная зарядка батареи (станция).</summary>
        public void Refill()
        {
            Charges = MaxCharges;
            _rechargeTimer = 0f;
            RefreshIndicators();
        }

        void OnStationArrived(StationController station, bool lateBoarding)
        {
            if (config.stationRefillsTools && station.Config != null && station.Config.restoresTools)
                Refill();
        }

        void Update()
        {
            if (_tractionLocked && Time.time >= _tractionUntil)
                ReleaseTraction();
            if (flash != null && flash.enabled && Time.time >= _flashUntil)
                flash.enabled = false;

            if (Charges < MaxCharges)
            {
                _rechargeTimer += Time.deltaTime;
                if (_rechargeTimer >= config.shockRechargeTime)
                {
                    Charges++;
                    _rechargeTimer = 0f;
                }
            }
            else
            {
                _rechargeTimer = 0f;
            }

            RefreshIndicators();
        }

        void ReleaseTraction()
        {
            if (!_tractionLocked)
                return;
            _tractionLocked = false;
            if (tractionInterlock != null)
                tractionInterlock.SetLock(InterlockReason, false);
        }

        void RefreshIndicators()
        {
            for (var i = 0; i < chargeLamps.Length; i++)
            {
                if (chargeLamps[i] == null)
                    continue;
                var mode = LampMode.Off;
                if (i < Charges)
                    mode = LampMode.On;
                else if (i == Charges)
                    mode = LampMode.Blink;
                chargeLamps[i].SetMode(mode);
            }
            if (readyLamp != null)
            {
                var mode = LampMode.Off;
                if (CanShock)
                    mode = LampMode.On;
                else if (Charges > 0)
                    mode = LampMode.Blink;
                readyLamp.SetMode(mode);
            }
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }
    }
}
