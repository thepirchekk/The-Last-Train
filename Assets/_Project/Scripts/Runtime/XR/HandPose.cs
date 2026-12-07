using UnityEngine;

namespace LastTrain.XR
{
    /// <summary>
    /// Поза модели руки: указательный палец вытянут для кнопок пульта, кулак — когда рука держит рукоятку
    /// или машинист сжал Grip.
    /// </summary>
    public sealed class HandPose : MonoBehaviour
    {
        [SerializeField] HandController hand;
        [SerializeField] GameObject point;
        [SerializeField] GameObject fist;
        [SerializeField, Range(0f, 1f)] float fistGrip = 0.55f;

        public bool IsFist => fist != null && fist.activeSelf;

        void Awake()
        {
            if (hand == null)
                hand = GetComponentInParent<HandController>();
        }

        void Update()
        {
            var input = XRInputService.Instance;
            bool gripping = false;
            if (hand != null)
            {
                if (hand.IsHolding)
                    gripping = true;
                else if (input != null && input.GetGrip(hand.Side) >= fistGrip)
                    gripping = true;
            }
            if (point != null && point.activeSelf == gripping)
                point.SetActive(!gripping);
            if (fist != null && fist.activeSelf != gripping)
                fist.SetActive(gripping);
        }
    }
}
