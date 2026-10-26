using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Звук хода (RoadMap, Фаза 16): гул колёс по скорости, двойной стук на рельсовых стыках и визг тормозов.
    /// Стыки считаются по пройденному пути, поэтому ритм сам ускоряется с разгоном.
    /// </summary>
    public sealed class TrainSounds : MonoBehaviour
    {
        [SerializeField] TrainController train;
        [SerializeField] AudioSource wheels;
        [SerializeField] AudioSource joints;
        [SerializeField] AudioSource brakes;
        [SerializeField] AudioClip jointClip;
        [Tooltip("Скорость, на которой гул колёс звучит в полную силу, м/с")]
        [SerializeField, Min(1f)] float fullSpeed = 22f;
        [SerializeField] Vector2 wheelPitch = new(0.6f, 1.35f);
        [SerializeField, Range(0f, 1f)] float wheelVolume = 0.55f;
        [Tooltip("Длина рельса между стыками, м")]
        [SerializeField, Min(1f)] float jointSpacing = 25f;
        [Tooltip("Расстояние между тележками: второй удар стыка")]
        [SerializeField, Min(0.5f)] float bogieSpacing = 12.5f;
        [SerializeField, Range(0f, 1f)] float jointVolume = 0.45f;
        [Tooltip("Ниже этой скорости тормоза не визжат, м/с")]
        [SerializeField, Min(0f)] float squealMinSpeed = 1.5f;
        [SerializeField, Range(0f, 1f)] float brakeVolume = 0.35f;
        [SerializeField, Min(0.01f)] float fade = 0.25f;

        float _nextJoint;
        float _nextBogie = float.PositiveInfinity;
        float _brakeLevel;

        public int JointsPlayed { get; private set; }

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
        }

        void Start()
        {
            if (train != null)
                _nextJoint = Mathf.Ceil(train.Distance / jointSpacing) * jointSpacing;
            StartLoop(wheels);
            StartLoop(brakes);
        }

        static void StartLoop(AudioSource source)
        {
            if (source == null)
                return;
            source.loop = true;
            source.volume = 0f;
            if (!source.isPlaying)
                source.Play();
        }

        void Update()
        {
            if (train == null)
                return;
            var speed = train.Speed;
            var k = Mathf.Clamp01(speed / fullSpeed);
            var step = Time.deltaTime / fade;

            if (wheels != null)
            {
                wheels.volume = Mathf.MoveTowards(wheels.volume, wheelVolume * Mathf.Sqrt(k), step);
                wheels.pitch = Mathf.Lerp(wheelPitch.x, wheelPitch.y, k);
            }

            var braking = (train.Notch < ThrottleNotch.Neutral || train.ProtectionBraking || train.DeadmanBraking || train.ForceBrake) && speed > squealMinSpeed;
            _brakeLevel = Mathf.MoveTowards(_brakeLevel, braking ? 1f : 0f, step);
            if (brakes != null)
            {
                // Визг сильнее на малой скорости перед остановкой.
                brakes.volume = brakeVolume * _brakeLevel * Mathf.Lerp(1f, 0.5f, k);
                brakes.pitch = Mathf.Lerp(1.15f, 0.9f, k);
            }

            UpdateJoints(speed);
        }

        void UpdateJoints(float speed)
        {
            var distance = train.Distance;
            // Телепорт или откат: заново выравниваемся по стыкам без пачки ударов.
            if (distance < _nextJoint - jointSpacing * 1.5f || distance > _nextJoint + jointSpacing * 1.5f)
            {
                _nextJoint = Mathf.Ceil(distance / jointSpacing) * jointSpacing;
                _nextBogie = float.PositiveInfinity;
            }
            if (distance >= _nextJoint)
            {
                PlayJoint(speed);
                _nextBogie = _nextJoint + bogieSpacing;
                _nextJoint += jointSpacing;
            }
            if (distance >= _nextBogie)
            {
                PlayJoint(speed);
                _nextBogie = float.PositiveInfinity;
            }
        }

        void PlayJoint(float speed)
        {
            if (joints == null || jointClip == null || speed < 0.5f)
                return;
            joints.pitch = Random.Range(0.92f, 1.08f);
            joints.PlayOneShot(jointClip, jointVolume * Mathf.Clamp01(speed / fullSpeed * 1.5f));
            JointsPlayed++;
        }
    }
}
