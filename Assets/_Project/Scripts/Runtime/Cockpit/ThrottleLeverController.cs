using System;
using LastTrain.Config;
using LastTrain.Train;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Рукоятка контроллера машиниста (GDD, раздел 7.2). Левая рука держит GrabHandle; ход руки вдоль оси пьедестала
    /// переводится в дискретные положения: вперёд — тяга 1–3, на себя — торможение 1–3 и экстренное.
    /// Отпущенная рукоятка возвращается в нейтраль, а через deadmanTimeout включается служебное торможение.
    /// </summary>
    public sealed class ThrottleLeverController : MonoBehaviour, IThrottleInput
    {
        [SerializeField] GrabHandle handle;
        [Tooltip("Поворотная часть рукоятки (вал и шар), вращается вокруг локальной X")]
        [SerializeField] Transform pivot;
        [Tooltip("Локальная +Z этого объекта — направление «от себя» (тяга)")]
        [SerializeField] Transform axisReference;
        [SerializeField] TrainConfig config;

        [Header("Ход")]
        [Tooltip("Ход руки на одну ступень, м")]
        [SerializeField, Min(0.005f)] float notchSpacing = 0.035f;
        [Tooltip("Доля ступени сверх половины, нужная для перехода (против дребезга)")]
        [SerializeField, Range(0f, 0.45f)] float hysteresis = 0.15f;
        [SerializeField] float anglePerNotch = 11f;
        [SerializeField, Min(0.001f)] float angleSmoothTime = 0.05f;

        [Header("Отклик")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip notchClip;
        [SerializeField] AudioClip emergencyClip;
        [SerializeField, Range(0f, 1f)] float notchHapticAmplitude = 0.35f;
        [SerializeField, Min(0f)] float notchHapticDuration = 0.03f;
        [SerializeField, Range(0f, 1f)] float emergencyHapticAmplitude = 0.9f;

        [Header("Рукоятка бдительности")]
        [SerializeField] IndicatorLamp deadmanLamp;
        [Tooltip("За сколько секунд до срабатывания лампа начинает мигать")]
        [SerializeField, Min(0f)] float deadmanWarningLead = 1.5f;

        /// <summary>Старое и новое положение.</summary>
        public event Action<int, int> NotchChanged;

        float _reference;
        float _angle;
        float _angleVelocity;
        int? _debugNotch;

        public int Notch { get; private set; }
        public bool IsHeld => _debugNotch.HasValue || (handle != null && handle.IsHeld);
        public float ReleasedTime { get; private set; }
        public bool DeadmanActive => !IsHeld && ReleasedTime >= DeadmanTimeout;
        public float DeadmanTimeout => config != null ? config.deadmanTimeout : 3f;
        public HandSide HolderSide => handle != null && handle.Holder != null ? handle.Holder.Side : HandSide.None;

        void OnEnable()
        {
            if (handle == null)
                return;
            handle.Grabbed += OnGrabbed;
            handle.Released += OnReleased;
        }

        void OnDisable()
        {
            if (handle == null)
                return;
            handle.Grabbed -= OnGrabbed;
            handle.Released -= OnReleased;
        }

        /// <summary>Отладка без гарнитуры: зафиксировать положение (считается, что рукоятку держат). null — отпустить.</summary>
        public void SetDebugNotch(int? notch)
        {
            if (notch.HasValue)
                _debugNotch = Mathf.Clamp(notch.Value, ThrottleNotch.Emergency, ThrottleNotch.MaxTraction);
            else
                _debugNotch = null;
            if (!_debugNotch.HasValue && (handle == null || !handle.IsHeld))
                SetNotch(ThrottleNotch.Neutral);
        }

        void OnGrabbed(GrabHandle _, HandController hand)
        {
            // Опорная точка такая, чтобы захват не сдвигал рукоятку.
            _reference = HandAxis() - Notch * notchSpacing;
        }

        void OnReleased(GrabHandle _, HandController hand)
        {
            if (!_debugNotch.HasValue)
                SetNotch(ThrottleNotch.Neutral);
        }

        void Update()
        {
            if (Time.timeScale <= 0f || CabScreenMenu.IsOpen)
                return;
            if (_debugNotch.HasValue)
            {
                SetNotch(_debugNotch.Value);
                ReleasedTime = 0f;
            }
            else if (handle != null && handle.IsHeld)
            {
                var raw = (HandAxis() - _reference) / notchSpacing;
                if (Mathf.Abs(raw - Notch) > 0.5f + hysteresis)
                    SetNotch(Mathf.Clamp(Mathf.RoundToInt(raw), ThrottleNotch.Emergency, ThrottleNotch.MaxTraction));
                ReleasedTime = 0f;
            }
            else
            {
                ReleasedTime += Time.deltaTime;
            }

            _angle = Mathf.SmoothDamp(_angle, Notch * anglePerNotch, ref _angleVelocity, angleSmoothTime);
            if (pivot != null)
                pivot.localRotation = Quaternion.Euler(_angle, 0f, 0f);

            UpdateDeadmanLamp();
        }

        float HandAxis()
        {
            var reference = axisReference != null ? axisReference : transform;
            return reference.InverseTransformPoint(handle.HolderTrackedGrabPosition).z;
        }

        void SetNotch(int notch)
        {
            if (notch == Notch)
                return;
            var previous = Notch;
            Notch = notch;

            var emergency = notch == ThrottleNotch.Emergency;
            Haptics.Pulse(HolderSide, emergency ? emergencyHapticAmplitude : notchHapticAmplitude, emergency ? 0.12f : notchHapticDuration);
            var clip = emergency && emergencyClip != null ? emergencyClip : notchClip;
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
            NotchChanged?.Invoke(previous, notch);
        }

        void UpdateDeadmanLamp()
        {
            if (deadmanLamp == null)
                return;
            if (DeadmanActive)
                deadmanLamp.SetMode(LampMode.On);
            else if (!IsHeld && ReleasedTime >= DeadmanTimeout - deadmanWarningLead)
                deadmanLamp.SetMode(LampMode.Blink);
            else
                deadmanLamp.SetMode(LampMode.Off);
        }
    }
}
