using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Экран коротких сообщений перед глазами: текст держится пару секунд и плавно гаснет.
    /// Постоянного HUD нет — всё остальное на приборах кабины.
    /// </summary>
    public sealed class CabMessageDisplay : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField, Min(0f)] float fadeIn = 0.25f;
        [SerializeField, Min(0f)] float fadeOut = 0.6f;

        float _shownAt = -999f;
        float _duration;
        Color _baseColor;
        MeshRenderer _renderer;

        public bool IsVisible => _renderer != null && _renderer.enabled;
        public string Text => label != null ? label.text : null;

        void Awake()
        {
            if (label == null)
                label = GetComponentInChildren<TextMesh>(true);
            if (label != null)
            {
                _baseColor = label.color;
                _renderer = label.GetComponent<MeshRenderer>();
                _renderer.enabled = false;
            }
        }

        void OnEnable()
        {
            CabMessages.Shown += OnShown;
        }

        void OnDisable()
        {
            CabMessages.Shown -= OnShown;
        }

        void OnShown(string text, float duration)
        {
            if (label == null)
                return;
            label.text = text;
            _shownAt = Time.unscaledTime;
            _duration = Mathf.Max(duration, fadeIn + fadeOut);
            _renderer.enabled = true;
        }

        void Update()
        {
            if (_renderer == null || !_renderer.enabled)
                return;
            var age = Time.unscaledTime - _shownAt;
            if (age >= _duration)
            {
                _renderer.enabled = false;
                return;
            }
            var alpha = fadeIn > 0f ? Mathf.Clamp01(age / fadeIn) : 1f;
            if (fadeOut > 0f)
                alpha = Mathf.Min(alpha, Mathf.Clamp01((_duration - age) / fadeOut));
            var color = _baseColor;
            color.a *= alpha;
            label.color = color;
        }
    }
}
