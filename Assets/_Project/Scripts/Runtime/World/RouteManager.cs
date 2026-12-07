using System;
using System.Linq;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.World
{
    public enum StationPhase
    {
        /// <summary>Едем к станции.</summary>
        Approaching,
        /// <summary>Остановились раньше допуска — подъезд малым ходом с ограничением скорости.</summary>
        Creeping,
        /// <summary>Двери открыты, идёт посадка.</summary>
        Boarding,
        /// <summary>Маршрут пройден (финальная станция обслужена).</summary>
        Completed
    }

    /// <summary>
    /// Ход поездки по маршруту (GDD, раздел 9): целевая станция, точка обязательной остановки для защиты,
    /// подъезд малым ходом, разрешение дверей только в зоне станции и со стороны платформы, отправление.
    /// Станцию можно пропустить: после зоны дверей маршрут переходит к следующей без пополнения ресурсов.
    /// </summary>
    public sealed class RouteManager : MonoBehaviour
    {
        [SerializeField] RouteConfig route;
        [SerializeField] TrainController train;
        [SerializeField] TrainDoors doors;
        [SerializeField] StationController[] stations = Array.Empty<StationController>();

        public RouteConfig Route => route;
        public int CurrentIndex { get; private set; }
        public int StationCount => stations.Length;
        public StationController Current => CurrentIndex < stations.Length ? stations[CurrentIndex] : null;
        public StationPhase Phase { get; private set; }
        public bool LateBoarding { get; private set; }
        public StopQuality CurrentQuality => Current != null ? Current.Evaluate(train.Distance) : StopQuality.OutOfZone;

        /// <summary>Сколько метров голове поезда до знака «СТОП» (минус — проскочил).</summary>
        public float DistanceToStop => Current != null ? Current.StopDistance - train.Distance : float.PositiveInfinity;

        /// <summary>Двери открылись на станции; второй аргумент — посадка медленнее.</summary>
        public event Action<StationController, bool> StationArrived;
        public event Action<StationController> StationDeparted;
        public event Action<StationController> FinalStationReached;
        public event Action<StationController> StationSkipped;

        void Awake()
        {
            stations = stations.Where(s => s != null).OrderBy(s => s.StopDistance).ToArray();
            if (doors != null)
            {
                doors.CanOpen = CanOpenDoors;
                doors.StateChanged += OnDoorStateChanged;
            }
        }

        void OnDestroy()
        {
            if (doors != null)
                doors.StateChanged -= OnDoorStateChanged;
        }

        /// <summary>Подменить список станций (тесты, укороченный маршрут).</summary>
        public void SetStations(StationController[] list)
        {
            stations = list.Where(s => s != null).OrderBy(s => s.StopDistance).ToArray();
            CurrentIndex = 0;
            Phase = StationPhase.Approaching;
            LateBoarding = false;
        }

        void Update()
        {
            if (train == null)
                return;

            // Обрабатываем также несколько пропущенных станций после переноса/длинного кадра.
            while (Current != null && Phase != StationPhase.Boarding && Phase != StationPhase.Completed
                && (doors == null || doors.AllClosed) && train.Distance > Current.StopLimit + 0.05f)
            {
                var missed = Current;
                StationDeparted?.Invoke(missed); // Ожидающие остаются на платформе и учитываются потерянными.
                if (missed.IsFinal)
                {
                    Phase = StationPhase.Completed;
                    SetGameState(GameState.Arrival, GameState.Driving);
                }
                else
                {
                    CurrentIndex++;
                    Phase = StationPhase.Approaching;
                    LateBoarding = false;
                }
                StationSkipped?.Invoke(missed);
                Debug.Log($"[Route] Пропущена станция {missed.DisplayName}");
            }
            var station = Current;
            if (station == null || Phase == StationPhase.Completed)
            {
                train.StopLimitDistance = float.PositiveInfinity;
                train.SpeedLimit = float.PositiveInfinity;
                return;
            }

            // Защита конца сплайна остаётся в TrainController, обязательной остановки у платформы нет.
            train.StopLimitDistance = float.PositiveInfinity;
            if (Phase == StationPhase.Approaching && train.IsStopped && station.Evaluate(train.Distance) == StopQuality.Short)
            {
                Phase = StationPhase.Creeping;
                LateBoarding = true;
            }
            if (Phase == StationPhase.Creeping && train.Distance >= station.StopDistance - station.Tolerance)
                Phase = StationPhase.Approaching;
            if (Phase == StationPhase.Creeping && train.Config != null)
                train.SpeedLimit = train.Config.creepSpeed;
            else
                train.SpeedLimit = float.PositiveInfinity;
        }

        public bool CanOpenDoors(DoorSide side)
        {
            var station = Current;
            if (station == null || Phase == StationPhase.Completed)
                return false;
            if (!train.IsStopped || side != station.PlatformSide)
                return false;
            var quality = station.Evaluate(train.Distance);
            return quality == StopQuality.Precise || quality == StopQuality.Overrun;
        }

        void OnDoorStateChanged(DoorSide side, DoorState state)
        {
            var station = Current;
            if (station == null)
                return;

            if (state == DoorState.Opening && Phase != StationPhase.Boarding)
            {
                LateBoarding |= station.Evaluate(train.Distance) == StopQuality.Overrun;
                Phase = StationPhase.Boarding;
                train.SpeedLimit = float.PositiveInfinity;
                Debug.Log($"[Route] Станция {station.DisplayName}: двери открыты{(LateBoarding ? ", посадка медленнее" : string.Empty)}");
                SetGameState(station.IsFinal ? GameState.Arrival : GameState.StationStop, GameState.Driving);
                StationArrived?.Invoke(station, LateBoarding);
                if (station.IsFinal)
                    FinalStationReached?.Invoke(station);
            }
            else if (Phase == StationPhase.Boarding && doors.AllClosed)
            {
                StationDeparted?.Invoke(station);
                if (station.IsFinal)
                {
                    Phase = StationPhase.Completed;
                    return;
                }
                Debug.Log($"[Route] Отправление со станции {station.DisplayName}");
                CurrentIndex++;
                Phase = StationPhase.Approaching;
                LateBoarding = false;
                SetGameState(GameState.Driving, GameState.StationStop);
            }
        }

        static void SetGameState(GameState next, GameState expectedCurrent)
        {
            var game = GameManager.Instance;
            if (game != null && game.State == expectedCurrent)
                game.TrySetState(next);
        }
    }
}
