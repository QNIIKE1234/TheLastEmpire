using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TheLastEmpire
{
    public class FloatingDamageNumber : MonoBehaviour
    {
        private TextMeshPro _mainText;
        private TextMeshPro _shadowText;

        private float _lifetime = 0.85f;
        private float _age = 0f;
        private Vector3 _startPosition;
        private Vector3 _velocity;
        private float _initialScaleMultiplier = 1f;
        public static float GlobalScaleMultiplier = 1.5f; // ขยายขนาดตัวเลขดาเมจเพิ่ม 50% (1.5x)
        private Color _baseColor;
        private Color _shadowColor = new Color(0f, 0f, 0f, 0.90f);
        private System.Action<FloatingDamageNumber> _onCompleteCallback;

        private static TMP_FontAsset _cachedFontAsset;
        private static Camera _cachedCamera;
        private static readonly Dictionary<TMP_FontAsset, Material> _sharedOutlineMaterials = new Dictionary<TMP_FontAsset, Material>();

        // Bold stylized comic black outline matching the game's black-ink VFX aesthetic
        private const float OutlineWidthValue = 0.30f;
        private const float OutlineSoftnessValue = 0.02f;
        private const float FaceDilateValue = 0.08f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _cachedFontAsset = null;
            _cachedCamera = null;
            _sharedOutlineMaterials.Clear();
        }

        private void Awake()
        {
            SetupComponents();
        }

        private static TMP_FontAsset ResolveDamageFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }
            if (_cachedFontAsset != null) return _cachedFontAsset;

            TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].name.IndexOf("Bungee", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _cachedFontAsset = loaded[i];
                    return _cachedFontAsset;
                }
            }
            if (loaded.Length > 0)
            {
                _cachedFontAsset = loaded[0];
            }
            return _cachedFontAsset;
        }

        /// <summary>
        /// Returns a single shared TMP Distance Field material per font with OUTLINE_ON enabled
        /// so every pooled damage number renders a crisp black outline with zero per-instance material leaks.
        /// </summary>
        private static Material GetOrCreateSharedOutlineMaterial(TMP_FontAsset fontAsset)
        {
            if (fontAsset == null || fontAsset.material == null) return null;

            if (_sharedOutlineMaterials.TryGetValue(fontAsset, out Material cached) && cached != null)
            {
                return cached;
            }

            Material outlineMat = new Material(fontAsset.material)
            {
                name = $"Mat_DamageNumber_BlackOutline_{fontAsset.name}"
            };

            // TextMeshPro/Mobile/Distance Field requires OUTLINE_ON keyword to render _OutlineWidth/_OutlineColor
            outlineMat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            outlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 1f));
            outlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidthValue);
            outlineMat.SetFloat(ShaderUtilities.ID_OutlineSoftness, OutlineSoftnessValue);
            outlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, FaceDilateValue);

            _sharedOutlineMaterials[fontAsset] = outlineMat;
            return outlineMat;
        }

        private void ApplyFontAndOutline(TMP_FontAsset fontAsset)
        {
            if (fontAsset == null) return;

            Material outlineMat = GetOrCreateSharedOutlineMaterial(fontAsset);

            if (_mainText != null)
            {
                if (_mainText.font != fontAsset) _mainText.font = fontAsset;
                if (outlineMat != null && _mainText.fontSharedMaterial != outlineMat)
                {
                    _mainText.fontSharedMaterial = outlineMat;
                }
            }

            if (_shadowText != null)
            {
                if (_shadowText.font != fontAsset) _shadowText.font = fontAsset;
                if (outlineMat != null && _shadowText.fontSharedMaterial != outlineMat)
                {
                    _shadowText.fontSharedMaterial = outlineMat;
                }
            }
        }

        private void SetupComponents()
        {
            if (_mainText != null) return;

            TMP_FontAsset fontAsset = ResolveDamageFont();

            // Drop shadow TMP object (rendered directly behind main text for extra depth on bright surfaces)
            GameObject shadowObj = new GameObject("ShadowText");
            shadowObj.transform.SetParent(transform, false);
            shadowObj.transform.localPosition = new Vector3(0.038f, -0.042f, 0.025f);

            _shadowText = shadowObj.AddComponent<TextMeshPro>();
            _shadowText.alignment = TextAlignmentOptions.Center;
            _shadowText.textWrappingMode = TextWrappingModes.NoWrap;
            _shadowText.extraPadding = true;
            _shadowText.sortingOrder = 550;
            _shadowText.rectTransform.sizeDelta = new Vector2(8f, 2f);

            // Main 3D TMP text component (matches the project's default Bungee-Regular SDF font!)
            _mainText = gameObject.GetComponent<TextMeshPro>();
            if (_mainText == null)
            {
                _mainText = gameObject.AddComponent<TextMeshPro>();
            }
            _mainText.alignment = TextAlignmentOptions.Center;
            _mainText.textWrappingMode = TextWrappingModes.NoWrap;
            _mainText.extraPadding = true;
            _mainText.sortingOrder = 551;
            _mainText.rectTransform.sizeDelta = new Vector2(8f, 2f);

            ApplyFontAndOutline(fontAsset);
        }

        public void Initialize(
            Vector3 worldPos,
            float damageAmount,
            bool isCrit,
            string overrideText,
            System.Action<FloatingDamageNumber> onComplete)
        {
            SetupComponents();
            _onCompleteCallback = onComplete;
            _age = 0f;

            // Keep font & shared black-outline material synced with current TMP default font asset
            ApplyFontAndOutline(ResolveDamageFont());

            // Add subtle random jitter to spawn position so consecutive hits don't overlap directly
            Vector3 jitter = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 0.35f), Random.Range(-0.2f, 0.2f));
            transform.position = worldPos + jitter;
            _startPosition = transform.position;

            // Initial upward drift velocity
            float upwardSpeed = isCrit ? 2.2f : 1.7f;
            float horizontalDrift = Random.Range(-0.45f, 0.45f);
            _velocity = new Vector3(horizontalDrift, upwardSpeed, 0f);

            string displayText;
            if (!string.IsNullOrEmpty(overrideText))
            {
                displayText = overrideText;
                _baseColor = new Color(0.65f, 0.85f, 1.0f); // Cool silver-cyan for Blocked
                _mainText.fontSize = 1.8f;
                _initialScaleMultiplier = 1.0f * GlobalScaleMultiplier;
                _lifetime = 0.75f;
            }
            else if (isCrit)
            {
                displayText = $"HEADSHOT! {Mathf.RoundToInt(damageAmount)}";
                _baseColor = new Color(1.0f, 0.28f, 0.10f); // Fiery blazing orange-red
                _mainText.fontSize = 1.8f;
                _initialScaleMultiplier = 1.0f * GlobalScaleMultiplier;
                _lifetime = 1.0f;
            }
            else
            {
                displayText = Mathf.RoundToInt(damageAmount).ToString();
                _baseColor = Color.white; // Crisp pure white for normal damage
                _mainText.fontSize = 1.8f;
                _initialScaleMultiplier = 1.0f * GlobalScaleMultiplier;
                _lifetime = 0.85f;
            }

            _mainText.text = displayText;
            _mainText.fontStyle = FontStyles.Bold;
            _mainText.color = _baseColor;

            if (_shadowText != null)
            {
                _shadowText.text = displayText;
                _shadowText.fontSize = _mainText.fontSize;
                _shadowText.fontStyle = _mainText.fontStyle;
                _shadowText.color = _shadowColor;
            }

            // Billboard immediately
            UpdateBillboard();
            transform.localScale = Vector3.one * (0.6f * _initialScaleMultiplier);
            gameObject.SetActive(true);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float progress = Mathf.Clamp01(_age / _lifetime);

            // Pop scale animation: punch up then settle
            float scale;
            if (progress < 0.18f)
            {
                float t = progress / 0.18f;
                scale = Mathf.Lerp(0.6f, 1.25f, t) * _initialScaleMultiplier;
            }
            else if (progress < 0.40f)
            {
                float t = (progress - 0.18f) / 0.22f;
                scale = Mathf.Lerp(1.25f, 1.0f, t) * _initialScaleMultiplier;
            }
            else
            {
                scale = 1.0f * _initialScaleMultiplier;
            }
            transform.localScale = Vector3.one * scale;

            // Upward drift with slight deceleration
            _velocity.y = Mathf.Max(0.4f, _velocity.y - Time.deltaTime * 1.5f);
            transform.position += _velocity * Time.deltaTime;

            // Fade out in the last 45% of lifetime
            float alpha = 1f;
            if (progress > 0.55f)
            {
                alpha = Mathf.Lerp(1f, 0f, (progress - 0.55f) / 0.45f);
            }

            _mainText.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
            if (_shadowText != null)
            {
                _shadowText.color = new Color(0f, 0f, 0f, alpha * 0.85f);
            }

            if (_age >= _lifetime)
            {
                gameObject.SetActive(false);
                _onCompleteCallback?.Invoke(this);
            }
        }

        private void LateUpdate()
        {
            UpdateBillboard();
        }

        private void UpdateBillboard()
        {
            if (_cachedCamera == null || !_cachedCamera.isActiveAndEnabled)
            {
                _cachedCamera = Camera.main;
            }
            if (_cachedCamera != null)
            {
                // Align rotation to match camera facing plane
                transform.rotation = _cachedCamera.transform.rotation;
            }
        }

        private static Font _cachedLegacyFont;

        public static Font GetBuiltinFont()
        {
            if (_cachedLegacyFont != null) return _cachedLegacyFont;
            try { _cachedLegacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (_cachedLegacyFont == null)
            {
                try { _cachedLegacyFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
            }
            return _cachedLegacyFont;
        }
    }
}
