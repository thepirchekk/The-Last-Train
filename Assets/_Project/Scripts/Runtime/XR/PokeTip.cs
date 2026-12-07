using System.Collections.Generic;
using UnityEngine;

namespace LastTrain.XR
{
    /// <summary>
    /// Кончик пальца, которым физически нажимаются кнопки пульта. Кнопки опрашивают реестр сами, физика не нужна.
    /// </summary>
    public sealed class PokeTip : MonoBehaviour
    {
        static readonly List<PokeTip> ActiveTips = new List<PokeTip>();

        public static IReadOnlyList<PokeTip> Active => ActiveTips;

        [SerializeField, Min(0.001f)] float radius = 0.009f;

        HandController _hand;

        public float Radius => radius;
        public Vector3 Position => transform.position;
        public HandSide Side => _hand != null ? _hand.Side : HandSide.None;

        void Awake()
        {
            _hand = GetComponentInParent<HandController>();
        }

        void OnEnable()
        {
            ActiveTips.Add(this);
        }

        void OnDisable()
        {
            ActiveTips.Remove(this);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
