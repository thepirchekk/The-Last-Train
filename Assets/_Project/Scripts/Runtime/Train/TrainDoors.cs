using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastTrain.Train
{
    public enum DoorSide
    {
        Left,
        Right
    }

    public enum DoorState
    {
        Closed,
        Opening,
        Open,
        Closing
    }

    /// <summary>
    /// Двери вагона по сторонам (GDD, раздел 7.4). Открытие разрешает внешний предикат (маршрут: поезд стоит в допуске),
    /// пока дверь не закрыта полностью, тяга заблокирована.
    /// </summary>
    public sealed class TrainDoors : MonoBehaviour
    {
        public const string InterlockReason = "doors";

        [Serializable]
        public struct Leaf
        {
            public Transform transform;
            [Tooltip("Смещение створки при полном открытии, в локальных координатах её родителя")]
            public Vector3 openOffset;
        }

        [SerializeField] TractionInterlock tractionInterlock;
        [SerializeField] Leaf[] leftLeaves = Array.Empty<Leaf>();
        [SerializeField] Leaf[] rightLeaves = Array.Empty<Leaf>();
        [SerializeField, Min(0.1f)] float openDuration = 1.6f;
        [SerializeField, Min(0.1f)] float closeDuration = 2.2f;

        [Header("Звук")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip openClip;
        [SerializeField] AudioClip closeClip;
        [SerializeField] AudioClip deniedClip;

        sealed class SideState
        {
            public DoorState State;
            public float Progress;
            public Vector3[] Closed;
        }

        readonly SideState _left = new SideState();
        readonly SideState _right = new SideState();

        /// <summary>Можно ли открыть двери этой стороны сейчас. Без предиката открытие запрещено.</summary>
        public Func<DoorSide, bool> CanOpen { get; set; }

        /// <summary>Сторона и новое состояние.</summary>
        public event Action<DoorSide, DoorState> StateChanged;
        public event Action<DoorSide> OpenDenied;

        public DoorState GetState(DoorSide side) => Get(side).State;
        public float GetProgress(DoorSide side) => Get(side).Progress;
        public bool AllClosed => _left.State == DoorState.Closed && _right.State == DoorState.Closed;
        public bool AnyFullyOpen => _left.State == DoorState.Open || _right.State == DoorState.Open;

        void Awake()
        {
            _left.Closed = Capture(leftLeaves);
            _right.Closed = Capture(rightLeaves);
        }

        // Удобные точки для UnityEvent кнопок пульта.
        public void OpenLeft() => RequestOpen(DoorSide.Left);
        public void OpenRight() => RequestOpen(DoorSide.Right);
        public void CloseLeft() => RequestClose(DoorSide.Left);
        public void CloseRight() => RequestClose(DoorSide.Right);

        public bool RequestOpen(DoorSide side)
        {
            var state = Get(side);
            if (state.State == DoorState.Open || state.State == DoorState.Opening)
                return true;
            if (CanOpen == null || !CanOpen(side))
            {
                Play(deniedClip);
                OpenDenied?.Invoke(side);
                return false;
            }

            SetState(side, state, DoorState.Opening);
            Play(openClip);
            return true;
        }

        public void RequestClose(DoorSide side)
        {
            var state = Get(side);
            if (state.State == DoorState.Closed || state.State == DoorState.Closing)
                return;
            SetState(side, state, DoorState.Closing);
            Play(closeClip);
        }

        /// <summary>
        /// Мировые центры дверных проёмов стороны (по закрытым створкам, пары «передняя/задняя»).
        /// Высота — середина створки; для точек на полу её нужно заменить на высоту пола.
        /// </summary>
        public void GetDoorCenters(DoorSide side, List<Vector3> result)
        {
            result.Clear();
            var leaves = side == DoorSide.Left ? leftLeaves : rightLeaves;
            var closed = Get(side).Closed ?? Capture(leaves);
            for (var i = 0; i + 1 < leaves.Length; i += 2)
            {
                var a = leaves[i].transform;
                var b = leaves[i + 1].transform;
                if (a == null || b == null)
                    continue;
                result.Add((a.parent.TransformPoint(closed[i]) + b.parent.TransformPoint(closed[i + 1])) * 0.5f);
            }
        }

        /// <summary>Немедленно закрыть всё (новая поездка, разрушение поезда).</summary>
        public void ForceCloseAll()
        {
            foreach (var side in new[] { DoorSide.Left, DoorSide.Right })
            {
                var state = Get(side);
                state.Progress = 0f;
                Apply(side, 0f);
                if (state.State != DoorState.Closed)
                    SetState(side, state, DoorState.Closed);
            }
        }

        void Update()
        {
            Animate(DoorSide.Left, _left);
            Animate(DoorSide.Right, _right);
        }

        void Animate(DoorSide side, SideState state)
        {
            if (state.State == DoorState.Opening)
            {
                state.Progress = Mathf.Min(1f, state.Progress + Time.deltaTime / openDuration);
                if (state.Progress >= 1f)
                    SetState(side, state, DoorState.Open);
            }
            else if (state.State == DoorState.Closing)
            {
                state.Progress = Mathf.Max(0f, state.Progress - Time.deltaTime / closeDuration);
                if (state.Progress <= 0f)
                    SetState(side, state, DoorState.Closed);
            }
            else
            {
                return;
            }
            Apply(side, Mathf.SmoothStep(0f, 1f, state.Progress));
        }

        void Apply(DoorSide side, float t)
        {
            var leaves = side == DoorSide.Left ? leftLeaves : rightLeaves;
            var closed = Get(side).Closed;
            for (var i = 0; i < leaves.Length; i++)
            {
                if (leaves[i].transform != null)
                    leaves[i].transform.localPosition = closed[i] + leaves[i].openOffset * t;
            }
        }

        void SetState(DoorSide side, SideState state, DoorState next)
        {
            state.State = next;
            if (tractionInterlock != null)
                tractionInterlock.SetLock(InterlockReason, !AllClosed);
            StateChanged?.Invoke(side, next);
        }

        SideState Get(DoorSide side) => side == DoorSide.Left ? _left : _right;

        static Vector3[] Capture(Leaf[] leaves)
        {
            var result = new Vector3[leaves.Length];
            for (var i = 0; i < leaves.Length; i++)
                result[i] = leaves[i].transform != null ? leaves[i].transform.localPosition : Vector3.zero;
            return result;
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }
    }
}
