using LastTrain.Tools;
using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Тестовая цель Фазы 7 на путях: от гудка оглушается, отходит в нишу тоннеля и через время оглушения возвращается.
    /// </summary>
    public sealed class TestTrackTarget : MonoBehaviour, IHornTarget
    {
        [SerializeField] HornSystem horn;
        [SerializeField] Transform body;
        [SerializeField] float stepAside = 2.1f;
        [SerializeField, Min(0.1f)] float moveDuration = 0.8f;

        Vector3 _home;
        float _stunnedUntil = -1f;
        float _moveTime;

        public bool IsStunned => Time.time < _stunnedUntil;
        public int TimesStunned { get; private set; }
        public Vector3 Position => transform.position;
        public bool CanBeStunned => isActiveAndEnabled && !IsStunned;

        void Awake()
        {
            if (body == null)
                body = transform;
            _home = body.localPosition;
        }

        void Start()
        {
            if (horn == null)
                horn = FindAnyObjectByType<HornSystem>();
            if (horn != null)
                horn.RegisterTarget(this);
        }

        void OnDestroy()
        {
            if (horn != null)
                horn.UnregisterTarget(this);
        }

        public void Stun(float duration)
        {
            TimesStunned++;
            _stunnedUntil = Time.time + duration;
            _moveTime = 0f;
        }

        void Update()
        {
            _moveTime += Time.deltaTime;
            var aside = IsStunned ? Mathf.Clamp01(_moveTime / moveDuration) : Mathf.Clamp01(1f - (Time.time - _stunnedUntil) / moveDuration);
            // Шатается, закрывая уши, и уходит в нишу; после оглушения возвращается на пути.
            body.localPosition = _home + new Vector3(stepAside * Mathf.SmoothStep(0f, 1f, aside), 0f, 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, IsStunned ? Mathf.Sin(Time.time * 9f) * 12f : 0f);
        }
    }
}
