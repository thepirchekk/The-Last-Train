using System;
using UnityEngine;

namespace LastTrain.World
{
    /// <summary>
    /// Раздвижные ворота депо: створки уезжают в стороны по локальной оси X за заданное время.
    /// </summary>
    public sealed class DepotGate : MonoBehaviour
    {
        [SerializeField] Transform leftLeaf;
        [SerializeField] Transform rightLeaf;
        [SerializeField, Min(0.1f)] float slideDistance = 2.4f;
        [SerializeField, Min(0.1f)] float openDuration = 3.5f;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip openClip;

        Vector3 _leftClosed;
        Vector3 _rightClosed;
        float _progress;
        bool _opening;

        public bool IsOpening => _opening && _progress < 1f;
        public bool IsOpen => _progress >= 1f;

        public event Action Opened;

        void Awake()
        {
            if (leftLeaf != null)
                _leftClosed = leftLeaf.localPosition;
            if (rightLeaf != null)
                _rightClosed = rightLeaf.localPosition;
        }

        public void Open()
        {
            if (_opening)
                return;
            _opening = true;
            if (audioSource != null && openClip != null)
                audioSource.PlayOneShot(openClip);
        }

        void Update()
        {
            if (!_opening || _progress >= 1f)
                return;

            _progress = Mathf.Min(1f, _progress + Time.deltaTime / openDuration);
            var offset = Mathf.SmoothStep(0f, 1f, _progress) * slideDistance;
            if (leftLeaf != null)
                leftLeaf.localPosition = _leftClosed + Vector3.left * offset;
            if (rightLeaf != null)
                rightLeaf.localPosition = _rightClosed + Vector3.right * offset;

            if (_progress >= 1f)
                Opened?.Invoke();
        }
    }
}
