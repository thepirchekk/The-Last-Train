using System;
using LastTrain.XR;
using UnityEngine;
using UnityEngine.Events;

namespace LastTrain.Cockpit
{
    public enum ButtonMode
    {
        /// <summary>Обычная кнопка: событие Pressed один раз за нажатие.</summary>
        Momentary,
        /// <summary>Кнопка с удержанием (гудок): IsHeld и HeldTime, пока её держат, лёгкая вибрация.</summary>
        Hold
    }

    /// <summary>
    /// Физическая кнопка пульта, нажимаемая кончиком пальца (PokeTip). Ось хода — локальная -Y,
    /// верх колпачка в покое — локальный y = 0. Корень кнопки должен иметь единичный масштаб.
    /// Палец захватывается только при подходе спереди, поэтому кнопку нельзя «нажать» сбоку или снизу.
    /// </summary>
    public sealed class CockpitButton : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] string buttonId = "button";
        [SerializeField] ButtonMode mode = ButtonMode.Momentary;
        [SerializeField] bool locked;

        [Header("Геометрия")]
        [SerializeField] Transform cap;
        [SerializeField, Min(0.005f)] float radius = 0.025f;
        [SerializeField, Min(0.002f)] float pressDepth = 0.01f;
        [SerializeField, Min(0.005f)] float hoverDistance = 0.04f;
        [SerializeField, Range(0.1f, 1f)] float pressThreshold = 0.7f;
        [SerializeField, Range(0f, 0.9f)] float releaseThreshold = 0.35f;
        [Tooltip("Скорость возврата колпачка, м/с")]
        [SerializeField, Min(0.01f)] float returnSpeed = 0.2f;

        [Header("Отклик")]
        [SerializeField] Renderer capRenderer;
        [SerializeField] Color color = Color.white;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip pressClip;
        [SerializeField] AudioClip releaseClip;
        [SerializeField, Range(0f, 1f)] float hapticAmplitude = 0.5f;
        [SerializeField, Min(0f)] float hapticDuration = 0.04f;
        [SerializeField, Range(0f, 1f)] float holdHapticAmplitude = 0.15f;
        [SerializeField, Min(0.02f)] float holdHapticInterval = 0.1f;

        public UnityEvent onPressed = new UnityEvent();
        public UnityEvent onReleased = new UnityEvent();

        /// <summary>Кнопка и рука, которая её нажала (None — отладочное нажатие).</summary>
        public event Action<CockpitButton, HandSide> Pressed;
        public event Action<CockpitButton, HandSide> Released;

        PokeTip _activeTip;
        float _depth;
        Vector3 _capRestPosition;
        bool _simulatedHeld;
        float _nextHoldHaptic;
        MaterialPropertyBlock _block;
        Color _shownColor;

        public string Id => buttonId;
        public ButtonMode Mode => mode;
        public bool IsPressed { get; private set; }
        public bool IsHovered => _activeTip != null || _simulatedHeld;
        public bool IsHeld => mode == ButtonMode.Hold && IsPressed;
        public float HeldTime { get; private set; }
        public HandSide PressingHand { get; private set; }
        public int PressCount { get; private set; }
        public float NormalizedDepth => _depth / pressDepth;

        public bool Locked
        {
            get => locked;
            set
            {
                locked = value;
                if (locked && IsPressed)
                    Release();
            }
        }

        void Awake()
        {
            if (cap != null)
                _capRestPosition = cap.localPosition;
            _block = new MaterialPropertyBlock();
            ApplyColor(color, true);
        }

        void OnDisable()
        {
            _activeTip = null;
            _simulatedHeld = false;
            _depth = 0f;
            if (IsPressed)
                Release();
        }

        void Update()
        {
            UpdateActiveTip();

            var target = 0f;
            if (!locked && !CabScreenMenu.IsOpen)
            {
                if (_simulatedHeld)
                    target = pressDepth;
                else if (_activeTip != null)
                    target = ComputeDepth(_activeTip);
            }

            // Колпачок без задержки следует за пальцем внутрь и плавно возвращается пружиной.
            _depth = target >= _depth ? target : Mathf.MoveTowards(_depth, target, returnSpeed * Time.deltaTime);
            if (cap != null)
                cap.localPosition = _capRestPosition + Vector3.down * _depth;

            var normalized = _depth / pressDepth;
            if (!IsPressed && normalized >= pressThreshold)
                Press();
            else if (IsPressed && normalized <= releaseThreshold)
                Release();

            if (IsPressed)
            {
                HeldTime += Time.deltaTime;
                if (mode == ButtonMode.Hold && Time.time >= _nextHoldHaptic)
                {
                    _nextHoldHaptic = Time.time + holdHapticInterval;
                    Haptics.Pulse(PressingHand, holdHapticAmplitude, holdHapticInterval);
                }
            }

            UpdateColor();
        }

        /// <summary>Отладочное нажатие без руки (мышь в редакторе, тесты).</summary>
        public void SetSimulatedHeld(bool held)
        {
            _simulatedHeld = held;
        }

        void Press()
        {
            IsPressed = true;
            HeldTime = 0f;
            PressCount++;
            PressingHand = _activeTip != null ? _activeTip.Side : HandSide.None;
            _nextHoldHaptic = Time.time + holdHapticInterval;
            PlayClip(pressClip);
            Haptics.Pulse(PressingHand, hapticAmplitude, hapticDuration);
            Pressed?.Invoke(this, PressingHand);
            onPressed.Invoke();
        }

        void Release()
        {
            IsPressed = false;
            PlayClip(releaseClip);
            Haptics.Pulse(PressingHand, hapticAmplitude * 0.5f, hapticDuration * 0.5f);
            Released?.Invoke(this, PressingHand);
            onReleased.Invoke();
            HeldTime = 0f;
        }

        void UpdateActiveTip()
        {
            if (_activeTip != null && (!_activeTip.isActiveAndEnabled || !IsInCaptureZone(_activeTip)))
                _activeTip = null;
            if (_activeTip != null)
                return;

            var bestHeight = float.MaxValue;
            foreach (var tip in PokeTip.Active)
            {
                var local = transform.InverseTransformPoint(tip.Position);
                var radial = new Vector2(local.x, local.z).magnitude;
                var bottom = local.y - tip.Radius;
                // Захват только спереди: кончик пальца над колпачком в зоне наведения.
                if (radial <= radius + tip.Radius && bottom >= -pressDepth * 0.5f && bottom <= hoverDistance && bottom < bestHeight)
                {
                    bestHeight = bottom;
                    _activeTip = tip;
                }
            }
        }

        bool IsInCaptureZone(PokeTip tip)
        {
            var local = transform.InverseTransformPoint(tip.Position);
            var radial = new Vector2(local.x, local.z).magnitude;
            var bottom = local.y - tip.Radius;
            return radial <= (radius + tip.Radius) * 1.5f && bottom >= -(pressDepth + 0.03f) && bottom <= hoverDistance * 1.5f;
        }

        float ComputeDepth(PokeTip tip)
        {
            var local = transform.InverseTransformPoint(tip.Position);
            var radial = new Vector2(local.x, local.z).magnitude;
            if (radial > radius + tip.Radius)
                return 0f;
            return Mathf.Clamp(-(local.y - tip.Radius), 0f, pressDepth);
        }

        void UpdateColor()
        {
            Color target;
            if (locked)
                target = Color.Lerp(color, Color.gray, 0.7f) * 0.5f;
            else if (IsPressed)
                target = color * 0.55f;
            else if (IsHovered)
                target = Color.Lerp(color, Color.white, 0.4f);
            else
                target = color;
            target.a = 1f;
            ApplyColor(target, false);
        }

        void ApplyColor(Color value, bool force)
        {
            if (capRenderer == null || (!force && value == _shownColor))
                return;
            _shownColor = value;
            capRenderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, value);
            capRenderer.SetPropertyBlock(_block);
        }

        void PlayClip(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(new Vector3(0f, hoverDistance * 0.5f, 0f), new Vector3(radius * 2f, hoverDistance, radius * 2f));
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(new Vector3(0f, -pressDepth * 0.5f, 0f), new Vector3(radius * 2f, pressDepth, radius * 2f));
        }
    }
}
