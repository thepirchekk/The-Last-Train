using System.Collections;
using UnityEngine;

namespace LastTrain.Core
{
    /// <summary>
    /// Плавное затемнение при смене сцен: чёрная плоскость сразу за ближней плоскостью отсечения камеры,
    /// поверх всего и в обоих глазах VR. Живёт вместе с GameManager и сама переходит к камере новой сцены.
    /// Материал — Resources/M_ScreenFade (шейдер LastTrain/ScreenFade).
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");

        Material _material;
        Transform _quad;
        Renderer _renderer;

        /// <summary>0 — картинку видно, 1 — полностью чёрное.</summary>
        public float Alpha { get; private set; }

        void Awake()
        {
            var source = Resources.Load<Material>("M_ScreenFade");
            if (source == null)
            {
                Debug.LogWarning("[ScreenFader] Нет Resources/M_ScreenFade — смена сцен без затемнения");
                enabled = false;
                return;
            }
            _material = new Material(source);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Screen Fade";
            Destroy(quad.GetComponent<Collider>());
            _quad = quad.transform;
            _quad.SetParent(transform, false);
            _renderer = quad.GetComponent<Renderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            Apply(0f);
        }

        void LateUpdate()
        {
            if (_quad == null)
                return;
            var camera = Camera.main;
            if (camera == null)
                return;
            // Плоскость шире поля зрения при любом FOV шлема: стоит у ближней плоскости и сильно растянута.
            var distance = camera.nearClipPlane + 0.01f;
            _quad.SetPositionAndRotation(camera.transform.position + camera.transform.forward * distance, camera.transform.rotation);
            _quad.localScale = Vector3.one * (distance * 20f);
        }

        /// <summary>Плавно к нужной непрозрачности. Идёт по реальному времени: работает и на паузе.</summary>
        public IEnumerator FadeTo(float target, float duration)
        {
            if (!enabled)
                yield break;
            var start = Alpha;
            for (var t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                Apply(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            Apply(target);
        }

        void Apply(float alpha)
        {
            Alpha = alpha;
            if (_material != null)
                _material.SetColor(ColorId, new Color(0f, 0f, 0f, alpha));
            if (_renderer != null)
                _renderer.enabled = alpha > 0.001f;
        }
    }
}
