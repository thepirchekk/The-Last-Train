using System;
using System.Collections.Generic;
using System.Linq;
using LastTrain.Train;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Passengers
{
    public enum PassengerLossReason
    {
        /// <summary>Двери закрыли раньше, чем все сели.</summary>
        LeftBehind,
        /// <summary>Ползун на крыше не побеждён до закрытия дверей (Фаза 9).</summary>
        Monster
    }

    /// <summary>
    /// Пассажиры маршрута (GDD, разделы 9.1–9.2): ждут на платформе следующей станции, после открытия дверей
    /// идут к ближайшей реальной двери и садятся за время посадки станции. Объекты берутся из пула.
    /// </summary>
    public sealed class PassengerSystem : MonoBehaviour
    {
        [Serializable]
        public struct Guest
        {
            public int stationOrder;
            public string displayName;
            public GameObject visual;
        }

        [SerializeField] RouteManager route;
        [SerializeField] TrainController train;
        [SerializeField] TrainDoors doors;
        [Tooltip("Кузов вагона: пассажиры на борту становятся его дочерними объектами")]
        [SerializeField] Transform carBody;
        [SerializeField] Passenger prefab;
        [Tooltip("Пасхалки: на станции с этим номером первый ожидающий выглядит как гость")]
        [SerializeField] Guest[] guests = Array.Empty<Guest>();
        [Tooltip("Облики обычных пассажиров; каждый ожидающий получает случайный")]
        [SerializeField] GameObject[] crowd = Array.Empty<GameObject>();
        [Tooltip("Места в вагоне в локальных координатах кузова")]
        [SerializeField] Vector3[] seatSlots = Array.Empty<Vector3>();
        [SerializeField, Min(0)] int prewarm = 24;
        [SerializeField, Min(0.1f)] float walkSpeed = 1.4f;
        [Tooltip("Доля времени посадки, за которую все успевают двинуться к дверям")]
        [SerializeField, Range(0f, 0.9f)] float startSpread = 0.4f;
        [Tooltip("После ухода поезда дальше этой дистанции оставшиеся на платформе возвращаются в пул")]
        [SerializeField, Min(5f)] float releaseDistance = 80f;

        readonly List<Passenger> _waiting = new List<Passenger>();
        readonly List<Passenger> _onBoard = new List<Passenger>();
        readonly List<Passenger> _behind = new List<Passenger>();
        readonly Stack<Passenger> _pool = new Stack<Passenger>();
        readonly List<Vector3> _doorBuffer = new List<Vector3>();
        Transform _poolRoot;
        StationController _spawnedFor;
        StationController _boardingAt;
        float _behindStopDistance;
        bool _lateBoarding;
        bool _doorsWereClosing;
        int _created;

        public int OnBoard => _onBoard.Count;
        public int WaitingCount => _waiting.Count;
        public int TotalBoarded { get; private set; }
        public int TotalLost { get; private set; }
        public int TotalDelivered { get; private set; }
        public int CreatedCount => _created;
        public int ActiveCount => _created - _pool.Count;
        public bool BoardingBlocked { get; private set; }
        public bool IsBoarding => _boardingAt != null;
        public int BoardingTarget { get; private set; }
        public int BoardedThisStop { get; private set; }

        /// <summary>Пассажир сел; второй аргумент — сколько теперь на борту.</summary>
        public event Action<Passenger, int> PassengerBoarded;
        public event Action<StationController, int, PassengerLossReason> PassengersLost;
        public event Action<int> PassengerDelivered;

        void Awake()
        {
            _poolRoot = new GameObject("[Passenger Pool]").transform;
            _poolRoot.SetParent(transform, false);
            for (var i = 0; i < prewarm; i++)
                _pool.Push(Create());
        }

        void OnEnable()
        {
            if (route != null)
            {
                route.StationArrived += OnStationArrived;
                route.StationDeparted += OnStationDeparted;
                route.StationSkipped += OnStationSkipped;
            }
            if (doors != null)
                doors.StateChanged += OnDoorStateChanged;
        }

        void OnDisable()
        {
            if (route != null)
            {
                route.StationArrived -= OnStationArrived;
                route.StationDeparted -= OnStationDeparted;
                route.StationSkipped -= OnStationSkipped;
            }
            if (doors != null)
                doors.StateChanged -= OnDoorStateChanged;
        }

        void Update()
        {
            if (route == null)
                return;

            var current = route.Phase == StationPhase.Completed ? null : route.Current;
            if (current != _spawnedFor)
            {
                _spawnedFor = current;
                if (current != null)
                    SpawnWaiting(current);
            }

            // Оставшиеся на прошлой станции исчезают, когда поезд отъехал достаточно далеко.
            if (_behind.Count > 0 && train.Distance - _behindStopDistance > releaseDistance)
            {
                foreach (var passenger in _behind)
                    Release(passenger);
                _behind.Clear();
            }
        }

        /// <summary>Паника из-за Ползуна на крыше: пассажиры не идут к дверям (GDD, раздел 9.1).</summary>
        public void SetBoardingBlocked(bool blocked)
        {
            BoardingBlocked = blocked;
            foreach (var passenger in _waiting)
                passenger.SetPanicking(blocked);
        }

        /// <summary>Часть ожидающих теряется (Ползун не побеждён до закрытия дверей). Возвращает число потерянных.</summary>
        public int LoseWaiting(int count, PassengerLossReason reason)
        {
            var station = _boardingAt != null ? _boardingAt : route.Current;
            var lost = 0;
            for (var i = _waiting.Count - 1; i >= 0 && lost < count; i--)
            {
                var passenger = _waiting[i];
                // Те, кто уже у самой двери, успевают заскочить.
                if (passenger.State == PassengerState.Walking && passenger.PathIndex >= 2)
                    continue;
                _waiting.RemoveAt(i);
                passenger.Halt();
                // Убегает к дальней стене платформы и исчезает.
                var away = passenger.transform.position;
                if (station != null)
                    away = station.PlatformPoint(station.transform.InverseTransformPoint(away).z, station.PlatformWidth - 0.3f);
                passenger.Walk(new[] { away }, walkSpeed * 2f, 0f, PassengerState.Fleeing, Release);
                lost++;
            }
            if (lost > 0)
            {
                TotalLost += lost;
                PassengersLost?.Invoke(station, lost, reason);
            }
            return lost;
        }

        void SpawnWaiting(StationController station)
        {
            var config = station.Config;
            if (config == null || config.isFinal || config.passengerCount <= 0)
                return;

            // Ждут напротив мест, где у вагона обычно оказываются двери при точной остановке.
            doors.GetDoorCenters(station.PlatformSide, _doorBuffer);
            var doorOffsets = new float[_doorBuffer.Count];
            for (var i = 0; i < _doorBuffer.Count; i++)
                doorOffsets[i] = train.transform.InverseTransformPoint(_doorBuffer[i]).z;
            if (doorOffsets.Length == 0)
                doorOffsets = new[] { -5f };

            var random = new System.Random(config.order * 7919);
            var facing = Quaternion.LookRotation(-station.transform.right * (station.PlatformSide == DoorSide.Right ? 1f : -1f));
            for (var i = 0; i < config.passengerCount; i++)
            {
                var along = doorOffsets[i % doorOffsets.Length] + (float)(random.NextDouble() * 3.0 - 1.5);
                var fromEdge = 0.8f + (float)random.NextDouble() * 2.6f;
                var passenger = Get();
                passenger.Spawn(station.PlatformPoint(along, fromEdge), facing, random.Next());
                GameObject guest = null;
                if (i == 0)
                    guest = GuestFor(config.order);
                if (guest != null)
                    passenger.SetAppearance(guest, true);
                else if (crowd.Length > 0)
                    passenger.SetAppearance(crowd[random.Next(crowd.Length)], false);
                passenger.Tag = station;
                _waiting.Add(passenger);
            }
        }

        void OnStationArrived(StationController station, bool lateBoarding)
        {
            if (station.IsFinal)
            {
                StartExit(station);
                return;
            }

            _boardingAt = station;
            _lateBoarding = lateBoarding;
            _doorsWereClosing = false;
            BoardingTarget = _waiting.Count;
            BoardedThisStop = 0;
            StartBoarding(station);
        }

        void StartBoarding(StationController station)
        {
            var config = station.Config;
            var boardingTime = config.boardingTime * (_lateBoarding ? config.lateBoardingMultiplier : 1f);

            doors.GetDoorCenters(station.PlatformSide, _doorBuffer);
            var floorY = carBody.position.y;
            var outward = train.transform.right * (station.PlatformSide == DoorSide.Right ? 1f : -1f);

            // Ближние к дверям идут первыми; позже стартующие идут быстрее, чтобы все уложились во время посадки.
            var queue = _waiting.OrderBy(p => NearestDistance(p.transform.position)).ToList();
            for (var i = 0; i < queue.Count; i++)
            {
                var passenger = queue[i];
                var door = Nearest(passenger.transform.position);
                door.y = floorY;
                var path = new[] { door + outward * 0.9f, door + outward * 0.05f, door - outward * 0.6f };
                var delay = 0f;
                if (queue.Count > 1)
                    delay = i / (float)(queue.Count - 1) * boardingTime * startSpread;
                var length = Vector3.Distance(passenger.transform.position, path[0]) + 1.55f;
                var speed = Mathf.Max(walkSpeed, length / Mathf.Max(0.5f, boardingTime * 0.95f - delay));
                passenger.Walk(path, speed, delay, PassengerState.Walking, OnReachedInside);
                if (BoardingBlocked)
                    passenger.SetPanicking(true);
            }
        }

        void OnReachedInside(Passenger passenger)
        {
            _waiting.Remove(passenger);
            var slot = seatSlots.Length > 0 ? seatSlots[Mathf.Min(_onBoard.Count, seatSlots.Length - 1)] : Vector3.zero;
            if (_onBoard.Count >= seatSlots.Length && seatSlots.Length > 0)
                slot += new Vector3(0f, 0f, -0.3f * (_onBoard.Count - seatSlots.Length + 1));
            passenger.Board(carBody, slot);
            _onBoard.Add(passenger);
            TotalBoarded++;
            BoardedThisStop++;
            PassengerBoarded?.Invoke(passenger, _onBoard.Count);
        }

        void OnDoorStateChanged(DoorSide side, DoorState state)
        {
            if (_boardingAt == null || side != _boardingAt.PlatformSide)
                return;

            // Двери открыли снова после закрытия — оставшиеся опять идут на посадку.
            if (state == DoorState.Opening && _doorsWereClosing)
            {
                _doorsWereClosing = false;
                if (_waiting.Count > 0)
                    StartBoarding(_boardingAt);
                return;
            }
            if (state != DoorState.Closing)
                return;
            _doorsWereClosing = true;

            // Кто ещё не дошёл до двери — остаётся на платформе; дошедшие успевают войти.
            foreach (var passenger in _waiting)
            {
                if (!IsCommitted(passenger))
                    passenger.ReturnToWaitSpot(walkSpeed);
            }
        }

        void OnStationDeparted(StationController station)
        {
            _boardingAt = null;
            if (station.IsFinal)
                return;

            // Успевшие к двери садятся сразу, остальные остаются на платформе.
            var committed = new List<Passenger>();
            foreach (var passenger in _waiting)
            {
                if (IsCommitted(passenger))
                    committed.Add(passenger);
            }
            foreach (var passenger in committed)
                OnReachedInside(passenger);

            var left = _waiting.Count;
            if (left > 0)
            {
                foreach (var passenger in _waiting)
                    passenger.Halt();
                TotalLost += left;
                _behind.AddRange(_waiting);
                _behindStopDistance = station.StopDistance;
                _waiting.Clear();
                PassengersLost?.Invoke(station, left, PassengerLossReason.LeftBehind);
            }
        }

        void OnStationSkipped(StationController station)
        {
            if (_spawnedFor == station || station.IsFinal || station.Config == null)
                return;
            int count = station.Config.passengerCount;
            TotalLost += count;
            if (count > 0)
                PassengersLost?.Invoke(station, count, PassengerLossReason.LeftBehind);
        }

        static bool IsCommitted(Passenger passenger)
        {
            return passenger.State == PassengerState.Walking && !passenger.Panicking && passenger.PathIndex >= 1;
        }

        void StartExit(StationController station)
        {
            doors.GetDoorCenters(station.PlatformSide, _doorBuffer);
            var floorY = carBody.position.y;
            var outward = train.transform.right * (station.PlatformSide == DoorSide.Right ? 1f : -1f);
            var random = new System.Random(4242);
            for (var i = 0; i < _onBoard.Count; i++)
            {
                var passenger = _onBoard[i];
                passenger.transform.SetParent(null, true);
                var door = Nearest(passenger.transform.position);
                door.y = floorY;
                var platform = door + outward * (2f + (float)random.NextDouble() * 2.5f) + train.transform.forward * (float)(random.NextDouble() * 4.0 - 2.0);
                passenger.Walk(new[] { door - outward * 0.6f, door + outward * 0.05f, platform }, walkSpeed * 1.2f, i * 0.25f, PassengerState.Exiting, OnExited);
            }
        }

        void OnExited(Passenger passenger)
        {
            _onBoard.Remove(passenger);
            TotalDelivered++;
            PassengerDelivered?.Invoke(TotalDelivered);
            // Вышедшие остаются стоять на платформе финальной станции.
            passenger.enabled = false;
        }

        Vector3 Nearest(Vector3 from)
        {
            var best = _doorBuffer.Count > 0 ? _doorBuffer[0] : carBody.position;
            var bestDistance = float.MaxValue;
            foreach (var door in _doorBuffer)
            {
                var d = (door - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = door;
                }
            }
            return best;
        }

        float NearestDistance(Vector3 from)
        {
            if (_doorBuffer.Count == 0)
                doors.GetDoorCenters(_boardingAt != null ? _boardingAt.PlatformSide : DoorSide.Left, _doorBuffer);
            return (Nearest(from) - from).sqrMagnitude;
        }

        GameObject GuestFor(int stationOrder)
        {
            foreach (var guest in guests)
            {
                if (guest.stationOrder == stationOrder)
                    return guest.visual;
            }
            return null;
        }

        Passenger Get()
        {
            return _pool.Count > 0 ? _pool.Pop() : Create();
        }

        Passenger Create()
        {
            var passenger = Instantiate(prefab, _poolRoot);
            passenger.gameObject.SetActive(false);
            _created++;
            return passenger;
        }

        void Release(Passenger passenger)
        {
            passenger.ReturnToPool(_poolRoot);
            _pool.Push(passenger);
        }
    }
}
