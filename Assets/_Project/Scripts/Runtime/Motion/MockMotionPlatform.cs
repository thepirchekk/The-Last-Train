using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Платформа для разработки без оборудования: запоминает команды и показывает их наклоном модели и в инспекторе.
    /// Флаг connected имитирует потерю соединения.
    /// </summary>
    public sealed class MockMotionPlatform : MonoBehaviour, IMotionPlatform
    {
        [SerializeField] bool connected = true;
        [Tooltip("Необязательная модель, которая наклоняется как платформа")]
        [SerializeField] Transform visual;
        [SerializeField] bool logCommands;

        float _lastSendTime = -1f;

        public string DisplayName => "Mock";
        public float LastPitch { get; private set; }
        public float LastRoll { get; private set; }
        public int CommandCount { get; private set; }
        public int NeutralCount { get; private set; }

        /// <summary>Наибольшая скорость изменения угла между командами, град/с: проверка «без рывков».</summary>
        public float MaxObservedAngularSpeed { get; private set; }

        public bool IsConnected
        {
            get => connected && isActiveAndEnabled;
            set => connected = value;
        }

        void OnEnable()
        {
            MotionPlatforms.Register(this);
        }

        void OnDisable()
        {
            MotionPlatforms.Unregister(this);
        }

        public void SendAngles(float pitch, float roll)
        {
            if (!IsConnected)
                return;
            // Адаптер работает в неотмасштабированном времени, чтобы возвращать платформу в нейтраль и на паузе.
            var now = Time.unscaledTime;
            if (_lastSendTime >= 0f && now > _lastSendTime)
            {
                var change = Mathf.Max(Mathf.Abs(pitch - LastPitch), Mathf.Abs(roll - LastRoll));
                MaxObservedAngularSpeed = Mathf.Max(MaxObservedAngularSpeed, change / (now - _lastSendTime));
            }
            _lastSendTime = now;
            LastPitch = pitch;
            LastRoll = roll;
            CommandCount++;
            if (visual != null)
                visual.localRotation = Quaternion.Euler(pitch, 0f, -roll);
            if (logCommands)
                Debug.Log($"[Motion:Mock] pitch {pitch:+0.00;-0.00} roll {roll:+0.00;-0.00}", this);
        }

        public void Neutral()
        {
            LastPitch = 0f;
            LastRoll = 0f;
            NeutralCount++;
            _lastSendTime = -1f;
            if (visual != null)
                visual.localRotation = Quaternion.identity;
            if (logCommands)
                Debug.Log("[Motion:Mock] neutral", this);
        }

        public void ResetStats()
        {
            CommandCount = 0;
            NeutralCount = 0;
            MaxObservedAngularSpeed = 0f;
        }
    }
}
