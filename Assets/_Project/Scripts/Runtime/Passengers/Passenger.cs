using System;
using UnityEngine;

namespace LastTrain.Passengers
{
    public enum PassengerState
    {
        Pooled,
        Waiting,
        Walking,
        OnBoard,
        Exiting,
        Fleeing
    }

    /// <summary>
    /// Лёгкий пассажир (GDD, раздел 9.2): идёт по ломаной из нескольких точек без NavMesh и анимаций.
    /// Сидящий в вагоне пассажир выключает Update, чтобы не тратить кадр.
    /// </summary>
    public sealed class Passenger : MonoBehaviour
    {
        [SerializeField] Renderer[] renderers;
        [SerializeField] Material[] variants;
        [SerializeField, Min(0f)] float panicJitter = 0.03f;

        Vector3[] _path = Array.Empty<Vector3>();
        int _pathIndex;
        float _speed;
        float _delay;
        Action<Passenger> _onPathComplete;
        Vector3 _waitSpot;
        Vector3 _panicAnchor;

        public PassengerState State { get; private set; } = PassengerState.Pooled;
        public bool Panicking { get; private set; }
        public int PathIndex => _pathIndex;
        public bool IsMoving => State == PassengerState.Walking || State == PassengerState.Exiting || State == PassengerState.Fleeing;
        public Vector3 WaitSpot => _waitSpot;
        public object Tag { get; set; }

        /// <summary>Пасхалка: облик гостя (а не случайный из толпы).</summary>
        public bool IsGuest { get; private set; }

        GameObject _guest;

        /// <summary>Облик пассажира (модель из толпы или гостя) вместо капсулы-заглушки, до возврата в пул.</summary>
        public void SetAppearance(GameObject visual, bool guest)
        {
            ClearGuest();
            IsGuest = guest && visual != null;
            if (visual == null)
                return;
            foreach (var r in renderers)
            {
                if (r != null)
                    r.enabled = false;
            }
            _guest = Instantiate(visual, transform);
            _guest.transform.localPosition = Vector3.zero;
        }

        void ClearGuest()
        {
            IsGuest = false;
            if (_guest == null)
                return;
            Destroy(_guest);
            _guest = null;
            foreach (var r in renderers)
            {
                if (r != null)
                    r.enabled = true;
            }
        }

        public void Spawn(Vector3 position, Quaternion rotation, int variant)
        {
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            _waitSpot = position;
            ApplyVariant(variant);
            State = PassengerState.Waiting;
            Panicking = false;
            enabled = true;
            gameObject.SetActive(true);
        }

        /// <summary>Пройти по точкам (мировые координаты) после задержки, затем вызвать onComplete.</summary>
        public void Walk(Vector3[] path, float speed, float delay, PassengerState walkingState, Action<Passenger> onComplete)
        {
            _path = path;
            _pathIndex = 0;
            _speed = Mathf.Max(0.1f, speed);
            _delay = Mathf.Max(0f, delay);
            _onPathComplete = onComplete;
            State = walkingState;
            enabled = true;
        }

        /// <summary>Отменить посадку: вернуться на место ожидания и ждать.</summary>
        public void ReturnToWaitSpot(float speed)
        {
            Walk(new[] { _waitSpot }, speed, 0f, PassengerState.Walking, p => p.State = PassengerState.Waiting);
        }

        /// <summary>Остановиться и забыть маршрут (поезд ушёл без этого пассажира).</summary>
        public void Halt()
        {
            if (Panicking)
                transform.position = _panicAnchor;
            _onPathComplete = null;
            _path = Array.Empty<Vector3>();
            _pathIndex = 0;
            Panicking = false;
            State = PassengerState.Waiting;
            enabled = false;
        }

        public void SetPanicking(bool panicking)
        {
            if (panicking && !Panicking)
                _panicAnchor = transform.position;
            else if (!panicking && Panicking)
                transform.position = _panicAnchor;
            Panicking = panicking;
            enabled = true;
        }

        /// <summary>Занять место в вагоне: дальше пассажир едет вместе с поездом и не обновляется.</summary>
        public void Board(Transform car, Vector3 localPosition)
        {
            transform.SetParent(car, false);
            transform.localPosition = localPosition;
            transform.localRotation = Quaternion.Euler(0f, localPosition.x > 0f ? -90f : 90f, 0f);
            State = PassengerState.OnBoard;
            Panicking = false;
            enabled = false;
        }

        public void ReturnToPool(Transform poolRoot)
        {
            ClearGuest();
            _onPathComplete = null;
            Tag = null;
            State = PassengerState.Pooled;
            Panicking = false;
            transform.SetParent(poolRoot, false);
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (Panicking && (State == PassengerState.Waiting || State == PassengerState.Walking))
            {
                // Паника: топчутся на месте и не идут к дверям.
                transform.position = _panicAnchor + new Vector3(Mathf.Sin(Time.time * 23f), 0f, Mathf.Cos(Time.time * 19f)) * panicJitter;
                return;
            }

            if (!IsMoving)
            {
                enabled = false;
                return;
            }

            if (_delay > 0f)
            {
                _delay -= Time.deltaTime;
                return;
            }

            var target = _path[_pathIndex];
            var position = Vector3.MoveTowards(transform.position, target, _speed * Time.deltaTime);
            var direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(direction);
            transform.position = position;

            if ((position - target).sqrMagnitude > 1e-6f)
                return;
            _pathIndex++;
            if (_pathIndex < _path.Length)
                return;

            var callback = _onPathComplete;
            _onPathComplete = null;
            if (State != PassengerState.OnBoard)
                State = PassengerState.Waiting;
            callback?.Invoke(this);
        }

        void ApplyVariant(int variant)
        {
            if (variants == null || variants.Length == 0 || renderers == null)
                return;
            var material = variants[Mathf.Abs(variant) % variants.Length];
            foreach (var r in renderers)
            {
                if (r != null)
                    r.sharedMaterial = material;
            }
        }
    }
}
