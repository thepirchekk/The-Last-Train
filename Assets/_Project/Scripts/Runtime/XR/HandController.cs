using UnityEngine;

namespace LastTrain.XR
{
    /// <summary>
    /// Рука машиниста на отслеживаемом контроллере: захват GrabHandle по Grip и мягкое притягивание визуальной кисти
    /// к точке крепления без телепорта. При потере трекинга рука скрывается и отпускает захват.
    /// </summary>
    public sealed class HandController : MonoBehaviour
    {
        [SerializeField] HandSide side = HandSide.Right;
        [Tooltip("Визуальная кисть — дочерний объект контроллера, по умолчанию в нулевой локальной позе")]
        [SerializeField] Transform visual;
        [Tooltip("Центр ладони на отслеживаемом контроллере")]
        [SerializeField] Transform grabPoint;
        [SerializeField, Range(0f, 1f)] float grabThreshold = 0.6f;
        [SerializeField, Range(0f, 1f)] float releaseThreshold = 0.35f;
        [Tooltip("Время притягивания и возврата кисти, с")]
        [SerializeField, Min(0.01f)] float magnetTime = 0.12f;

        GrabHandle _held;
        float _magnet;
        bool _gripLatched;
        Vector3 _visualRestLocalPosition;
        Quaternion _visualRestLocalRotation;
        Vector3 _grabInVisualPosition;
        Quaternion _grabInVisualRotation;
        Pose _lastAttachPose;

        public HandSide Side => side;
        public GrabHandle Held => _held;
        public bool IsHolding => _held != null;
        public Vector3 TrackedGrabPosition => grabPoint != null ? grabPoint.position : transform.position;

        /// <summary>0 — кисть на контроллере, 1 — полностью на точке крепления.</summary>
        public float MagnetWeight => _magnet;

        void Awake()
        {
            if (visual == null)
                return;
            _visualRestLocalPosition = visual.localPosition;
            _visualRestLocalRotation = visual.localRotation;
            if (grabPoint != null)
            {
                _grabInVisualPosition = visual.InverseTransformPoint(grabPoint.position);
                _grabInVisualRotation = Quaternion.Inverse(visual.rotation) * grabPoint.rotation;
            }
        }

        void OnDisable()
        {
            ReleaseHeld();
        }

        void Update()
        {
            var input = XRInputService.Instance;
            if (input == null)
                return;

            var tracked = input.IsTracked(side);
            if (visual != null && visual.gameObject.activeSelf != tracked)
                visual.gameObject.SetActive(tracked);
            if (!tracked)
            {
                _gripLatched = false;
                ReleaseHeld();
                return;
            }

            var grip = input.GetGrip(side);
            if (!_gripLatched && grip >= grabThreshold)
            {
                _gripLatched = true;
                TryGrabNearest();
            }
            else if (_gripLatched && grip <= releaseThreshold)
            {
                _gripLatched = false;
                ReleaseHeld();
            }

            if (_held != null && Vector3.Distance(TrackedGrabPosition, _held.AttachPoint.position) > _held.BreakDistance)
                ReleaseHeld();

            var target = _held != null ? 1f : 0f;
            _magnet = Mathf.MoveTowards(_magnet, target, Time.deltaTime / magnetTime);
        }

        void LateUpdate()
        {
            if (visual == null)
                return;

            var restPosition = transform.TransformPoint(_visualRestLocalPosition);
            var restRotation = transform.rotation * _visualRestLocalRotation;
            if (_magnet <= 0f)
            {
                visual.SetPositionAndRotation(restPosition, restRotation);
                return;
            }

            if (_held != null)
                _lastAttachPose = new Pose(_held.AttachPoint.position, _held.AttachPoint.rotation);

            // Кисть ставится так, чтобы её центр ладони совпал с точкой крепления.
            var attachedRotation = _lastAttachPose.rotation * Quaternion.Inverse(_grabInVisualRotation);
            var attachedPosition = _lastAttachPose.position - attachedRotation * _grabInVisualPosition;

            var t = Mathf.SmoothStep(0f, 1f, _magnet);
            visual.SetPositionAndRotation(
                Vector3.Lerp(restPosition, attachedPosition, t),
                Quaternion.Slerp(restRotation, attachedRotation, t));
        }

        void TryGrabNearest()
        {
            GrabHandle best = null;
            var bestDistance = float.MaxValue;
            var position = TrackedGrabPosition;
            foreach (var handle in GrabHandle.Active)
            {
                if (handle.IsHeld || !handle.Accepts(side))
                    continue;
                var distance = Vector3.Distance(position, handle.AttachPoint.position);
                if (distance <= handle.GrabRadius && distance < bestDistance)
                {
                    best = handle;
                    bestDistance = distance;
                }
            }

            if (best == null)
                return;
            _held = best;
            best.NotifyGrabbed(this);
        }

        public void ReleaseHeld()
        {
            if (_held == null)
                return;
            var handle = _held;
            _held = null;
            handle.NotifyReleased(this);
        }
    }
}
