using UnityEngine;

namespace LastTrain.Cockpit
{
    public enum LampMode
    {
        Off,
        On,
        /// <summary>Мигание-подсказка: «нажми меня следующим».</summary>
        Blink
    }

    /// <summary>
    /// Индикаторная лампа пульта. Цвет и свечение задаются через MaterialPropertyBlock, материал должен иметь включённую эмиссию.
    /// </summary>
    public sealed class IndicatorLamp : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Renderer lampRenderer;
        [SerializeField] Color color = Color.green;
        [SerializeField] LampMode mode = LampMode.Off;
        [SerializeField, Range(0f, 1f)] float offBrightness = 0.08f;
        [SerializeField, Min(0f)] float emissionStrength = 1.2f;
        [SerializeField, Min(0.1f)] float blinkRate = 2f;
        [SerializeField, Min(0.1f)] float errorBlinkRate = 10f;

        MaterialPropertyBlock _block;
        float _errorUntil;
        float _shownBrightness = -1f;

        public LampMode Mode => mode;
        public bool IsLit => mode == LampMode.On;

        public void SetMode(LampMode value)
        {
            mode = value;
        }

        /// <summary>Обесточить: лампа сразу гаснет полностью и больше не обновляется (поезд разрушен).</summary>
        public void PowerOff()
        {
            mode = LampMode.Off;
            _errorUntil = 0f;
            if (_block == null)
                _block = new MaterialPropertyBlock();
            Apply(0f);
            enabled = false;
        }

        /// <summary>Частое мигание поверх текущего режима — реакция на ошибочное нажатие.</summary>
        public void FlashError(float duration)
        {
            _errorUntil = Time.time + duration;
        }

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            Apply(Brightness());
        }

        void Update()
        {
            var brightness = Brightness();
            if (!Mathf.Approximately(brightness, _shownBrightness))
                Apply(brightness);
        }

        float Brightness()
        {
            if (Time.time < _errorUntil)
                return Square(errorBlinkRate) ? 1f : offBrightness;
            if (mode == LampMode.On)
                return 1f;
            if (mode == LampMode.Blink && Square(blinkRate))
                return 1f;
            return offBrightness;
        }

        static bool Square(float rate) => Mathf.Repeat(Time.time * rate, 1f) < 0.5f;

        void Apply(float brightness)
        {
            _shownBrightness = brightness;
            if (lampRenderer == null)
                return;
            lampRenderer.GetPropertyBlock(_block);
            var baseColor = color * Mathf.Lerp(0.25f, 1f, brightness);
            baseColor.a = 1f;
            _block.SetColor(BaseColorId, baseColor);
            _block.SetColor(EmissionColorId, color * (brightness > offBrightness ? emissionStrength * brightness : 0f));
            lampRenderer.SetPropertyBlock(_block);
        }
    }
}
