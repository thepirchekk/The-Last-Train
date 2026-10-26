using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Источник движения для платформы: продольное ускорение из TrainController,
    /// боковое — v²·кривизна сплайна (кривизна по изменению курса на отрезке вокруг поезда).
    /// </summary>
    public sealed class TrainMotionSource : MonoBehaviour, IMotionSource
    {
        [SerializeField] TrainController train;
        [Tooltip("Полудлина отрезка для оценки кривизны, м")]
        [SerializeField, Min(0.5f)] float curvatureProbe = 6f;

        public float LongitudinalAcceleration => train != null ? train.Acceleration : 0f;
        public float LateralAcceleration { get; private set; }

        /// <summary>Кривизна пути, 1/м: &gt; 0 — поворот вправо.</summary>
        public float Curvature { get; private set; }

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
        }

        void Update()
        {
            var track = train != null ? train.Track : null;
            if (track == null || track.Length <= curvatureProbe * 2f)
            {
                LateralAcceleration = 0f;
                return;
            }

            var d = Mathf.Clamp(train.Distance, curvatureProbe, track.Length - curvatureProbe);
            var behind = track.EvaluatePose(d - curvatureProbe);
            var ahead = track.EvaluatePose(d + curvatureProbe);
            var up = behind.up;
            var yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(behind.forward, up), Vector3.ProjectOnPlane(ahead.forward, up), up);
            Curvature = yaw * Mathf.Deg2Rad / (curvatureProbe * 2f);

            // В правом повороте машиниста прижимает влево.
            LateralAcceleration = -train.Speed * train.Speed * Curvature;
        }
    }
}
