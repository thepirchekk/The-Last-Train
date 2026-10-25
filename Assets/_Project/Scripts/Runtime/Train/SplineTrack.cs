using UnityEngine;
using UnityEngine.Splines;

namespace LastTrain.Train
{
    /// <summary>
    /// Путь поезда поверх SplineContainer с таблицей «длина дуги → параметр t»,
    /// чтобы поезд шёл по сплайну с равномерной скоростью. Сплайн считается статичным.
    /// </summary>
    [RequireComponent(typeof(SplineContainer))]
    public sealed class SplineTrack : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] float sampleSpacing = 0.5f;

        SplineContainer _container;
        float[] _distances;
        float[] _parameters;

        public float Length { get; private set; }

        void Awake()
        {
            Build();
        }

        public void Build()
        {
            _container = GetComponent<SplineContainer>();
            var approxLength = Mathf.Max(0.01f, _container.CalculateLength());
            var count = Mathf.Max(2, Mathf.CeilToInt(approxLength / sampleSpacing) + 1);
            _distances = new float[count];
            _parameters = new float[count];

            var previous = (Vector3)_container.EvaluatePosition(0f);
            var total = 0f;
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)(count - 1);
                var point = (Vector3)_container.EvaluatePosition(t);
                total += Vector3.Distance(previous, point);
                previous = point;
                _distances[i] = total;
                _parameters[i] = t;
            }
            Length = total;
        }

        public float DistanceToParameter(float distance)
        {
            if (_distances == null)
                Build();
            distance = Mathf.Clamp(distance, 0f, Length);

            int low = 0, high = _distances.Length - 1;
            while (high - low > 1)
            {
                var mid = (low + high) / 2;
                if (_distances[mid] < distance)
                    low = mid;
                else
                    high = mid;
            }

            var span = _distances[high] - _distances[low];
            var k = span > 1e-5f ? (distance - _distances[low]) / span : 0f;
            return Mathf.Lerp(_parameters[low], _parameters[high], k);
        }

        /// <summary>Мировая поза на пути: позиция и поворот по касательной и нормали сплайна.</summary>
        public Pose EvaluatePose(float distance)
        {
            _container.Evaluate(DistanceToParameter(distance), out var position, out var tangent, out var up);
            var forward = ((Vector3)tangent).sqrMagnitude > 1e-8f ? (Vector3)tangent : Vector3.forward;
            var upVector = ((Vector3)up).sqrMagnitude > 1e-8f ? (Vector3)up : Vector3.up;
            return new Pose(position, Quaternion.LookRotation(forward, upVector));
        }

        void OnDrawGizmosSelected()
        {
            if (_distances == null || _container == null)
                return;
            // Метки каждые 50 м — для расстановки станций и точек спавна.
            Gizmos.color = Color.cyan;
            for (var d = 0f; d <= Length; d += 50f)
                Gizmos.DrawWireSphere(EvaluatePose(d).position, 0.5f);
        }
    }
}
