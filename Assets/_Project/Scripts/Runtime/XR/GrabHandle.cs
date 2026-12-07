using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace LastTrain.XR
{
    /// <summary>
    /// Зона захвата (заготовка рукоятки машиниста): рука с зажатым Grip внутри радиуса захватывает её,
    /// визуальная кисть мягко притягивается к точке крепления. Сам контроллер продолжает отслеживаться,
    /// его позицию читают системы вроде ThrottleLeverController.
    /// </summary>
    public sealed class GrabHandle : MonoBehaviour
    {
        static readonly List<GrabHandle> ActiveHandles = new List<GrabHandle>();

        public static IReadOnlyList<GrabHandle> Active => ActiveHandles;

        [SerializeField] Transform attachPoint;
        [Tooltip("Недоступную рукоятку нельзя захватить (например, до завершения запуска)")]
        [SerializeField] bool interactable = true;
        [SerializeField, Min(0.01f)] float grabRadius = 0.1f;
        [Tooltip("Если реальный контроллер ушёл дальше этой дистанции от точки крепления, захват отпускается")]
        [SerializeField, Min(0.05f)] float breakDistance = 0.35f;
        [SerializeField] bool allowLeftHand = true;
        [SerializeField] bool allowRightHand = true;
        [SerializeField, Range(0f, 1f)] float grabHapticAmplitude = 0.4f;
        [SerializeField, Min(0f)] float grabHapticDuration = 0.06f;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip grabClip;

        public UnityEvent onGrabbed = new UnityEvent();
        public UnityEvent onReleased = new UnityEvent();

        public event Action<GrabHandle, HandController> Grabbed;
        public event Action<GrabHandle, HandController> Released;

        public Transform AttachPoint => attachPoint != null ? attachPoint : transform;
        public float GrabRadius => grabRadius;
        public float BreakDistance => breakDistance;
        public HandController Holder { get; private set; }
        public bool IsHeld => Holder != null;

        /// <summary>Позиция реального (не притянутого) контроллера держащей руки.</summary>
        public Vector3 HolderTrackedGrabPosition => Holder != null ? Holder.TrackedGrabPosition : AttachPoint.position;

        void OnEnable()
        {
            ActiveHandles.Add(this);
        }

        void OnDisable()
        {
            ActiveHandles.Remove(this);
            if (Holder != null)
                Holder.ReleaseHeld();
        }

        public bool Interactable
        {
            get => interactable;
            set
            {
                interactable = value;
                if (!interactable && Holder != null)
                    Holder.ReleaseHeld();
            }
        }

        public bool Accepts(HandSide side)
        {
            if (!interactable)
                return false;
            if (side == HandSide.Left)
                return allowLeftHand;
            if (side == HandSide.Right)
                return allowRightHand;
            return false;
        }

        internal void NotifyGrabbed(HandController hand)
        {
            Holder = hand;
            Haptics.Pulse(hand.Side, grabHapticAmplitude, grabHapticDuration);
            if (audioSource != null && grabClip != null)
                audioSource.PlayOneShot(grabClip);
            Grabbed?.Invoke(this, hand);
            onGrabbed.Invoke();
        }

        internal void NotifyReleased(HandController hand)
        {
            if (Holder != hand)
                return;
            Holder = null;
            Released?.Invoke(this, hand);
            onReleased.Invoke();
        }

        void OnDrawGizmos()
        {
            Gizmos.color = IsHeld ? Color.green : new Color(1f, 0.6f, 0f);
            Gizmos.DrawWireSphere(AttachPoint.position, grabRadius);
        }
    }
}
