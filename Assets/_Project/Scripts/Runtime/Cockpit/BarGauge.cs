using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Столбчатый прибор: полоска растёт слева направо по локальной X. Ниже порога окрашивается в цвет тревоги.
    /// </summary>
    public sealed class BarGauge : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Transform fill;
        [SerializeField] Renderer fillRenderer;
        [SerializeField] Color normalColor = new Color(0.3f, 0.8f, 1f);
        [SerializeField] Color lowColor = new Color(1f, 0.3f, 0.15f);
        [SerializeField, Range(0f, 1f)] float lowThreshold = 0.25f;
        [SerializeField, Min(0f)] float emission = 0.8f;

        Vector3 _fullScale;
        Vector3 _fullPosition;
        MaterialPropertyBlock _block;
        float _shown = -1f;

        public float Fraction { get; private set; } = 1f;

        void Awake()
        {
            if (fill != null)
            {
                _fullScale = fill.localScale;
                _fullPosition = fill.localPosition;
            }
            _block = new MaterialPropertyBlock();
            SetFraction(Fraction);
        }

        /// <summary>Обесточить прибор: полоска гаснет и больше не обновляется.</summary>
        public void PowerOff()
        {
            if (fillRenderer != null)
                fillRenderer.enabled = false;
            enabled = false;
        }

        public void SetFraction(float fraction)
        {
            Fraction = Mathf.Clamp01(fraction);
            if (fill == null || Mathf.Abs(Fraction - _shown) < 0.002f)
                return;
            _shown = Fraction;

            var width = _fullScale.x;
            fill.localScale = new Vector3(Mathf.Max(0.0001f, width * Fraction), _fullScale.y, _fullScale.z);
            fill.localPosition = _fullPosition + new Vector3(-width * (1f - Fraction) * 0.5f, 0f, 0f);

            if (fillRenderer == null)
                return;
            var color = Fraction <= lowThreshold ? lowColor : normalColor;
            // Шкала может быть выключена (данные на экране пульта) и не прошла Awake.
            if (_block == null)
                _block = new MaterialPropertyBlock();
            fillRenderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _block.SetColor(EmissionColorId, color * emission);
            fillRenderer.SetPropertyBlock(_block);
        }
    }
}
