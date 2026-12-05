using UnityEngine;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// Live2D-style zero-GC UI portrait animator for layered 2D characters:
    /// - Smooth 3-frame randomized eye blinking (Open -> Half -> Closed -> Half -> Open) with occasional double-blinks
    /// - Organic wind-sway rotation + subtle elastic stretch on the back hair (ponytail) around its scrunchie pivot
    /// - Gentle idle breathing motion on the portrait root
    /// </summary>
    public class AnimatedCharacterPortraitUI : MonoBehaviour
    {
        [Header("Layered Portrait References")]
        [SerializeField] private RectTransform portraitRoot;
        [SerializeField] private RectTransform hairBackRect;
        [SerializeField] private Image eyesImage;

        [Header("Blink Sprites")]
        [SerializeField] private Sprite eyesOpenSprite;
        [SerializeField] private Sprite eyesHalfSprite;
        [SerializeField] private Sprite eyesClosedSprite;

        [Header("Eye Blink Settings")]
        [SerializeField] private float minBlinkInterval = 2.4f;
        [SerializeField] private float maxBlinkInterval = 5.2f;
        [SerializeField] private float halfBlinkDuration = 0.045f;
        [SerializeField] private float closedBlinkDuration = 0.085f;
        [SerializeField, Range(0f, 1f)] private float doubleBlinkChance = 0.22f;

        [Header("Back Hair Sway Settings")]
        [SerializeField] private float hairSwayAngleDeg = 4.5f;
        [SerializeField] private float hairSwaySpeed = 1.65f;
        [SerializeField] private float hairSecondaryAngleDeg = 1.35f;
        [SerializeField] private float hairSecondarySpeed = 3.4f;
        [SerializeField] private float hairElasticScale = 0.012f;

        [Header("Subtle Idle Breathing")]
        [SerializeField] private bool enableBreathing = false;
        [SerializeField] private float breathSpeed = 1.8f;
        [SerializeField] private float breathScaleY = 0.008f;
        [SerializeField] private float breathBobPixels = 3.0f;

        private enum BlinkPhase
        {
            Open,
            ClosingHalf,
            Closed,
            OpeningHalf,
            DoubleBlinkGap
        }

        private BlinkPhase _blinkPhase = BlinkPhase.Open;
        private float _blinkTimer;
        private bool _pendingDoubleBlink;

        private float _animTime;
        private Vector3 _baseRootScale;
        private Vector2 _baseRootPos;
        private float _baseHairZ;
        private Vector3 _baseHairScale;
        private bool _capturedDefaults;

        private void Awake()
        {
            CacheDefaults();
        }

        private void OnEnable()
        {
            CacheDefaults();
            _blinkPhase = BlinkPhase.Open;
            _pendingDoubleBlink = false;
            _blinkTimer = Random.Range(1.0f, Mathf.Max(1.2f, minBlinkInterval));
            SetEyeSprite(eyesOpenSprite);
        }

        private void CacheDefaults()
        {
            if (_capturedDefaults) return;

            if (portraitRoot == null) portraitRoot = transform as RectTransform;
            if (portraitRoot != null)
            {
                _baseRootScale = portraitRoot.localScale;
                _baseRootPos = portraitRoot.anchoredPosition;
            }
            if (hairBackRect != null)
            {
                _baseHairZ = hairBackRect.localEulerAngles.z;
                _baseHairScale = hairBackRect.localScale;
            }
            _capturedDefaults = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.1f) dt = 0.1f;
            _animTime += dt;

            UpdateBlink(dt);
            UpdateHairSway();
            UpdateBreathing();
        }

        private void UpdateBlink(float dt)
        {
            if (eyesImage == null || eyesOpenSprite == null || eyesClosedSprite == null) return;

            _blinkTimer -= dt;
            if (_blinkTimer > 0f) return;

            switch (_blinkPhase)
            {
                case BlinkPhase.Open:
                    _pendingDoubleBlink = Random.value < doubleBlinkChance;
                    if (eyesHalfSprite != null)
                    {
                        _blinkPhase = BlinkPhase.ClosingHalf;
                        _blinkTimer = halfBlinkDuration;
                        SetEyeSprite(eyesHalfSprite);
                    }
                    else
                    {
                        _blinkPhase = BlinkPhase.Closed;
                        _blinkTimer = closedBlinkDuration;
                        SetEyeSprite(eyesClosedSprite);
                    }
                    break;

                case BlinkPhase.ClosingHalf:
                    _blinkPhase = BlinkPhase.Closed;
                    _blinkTimer = closedBlinkDuration;
                    SetEyeSprite(eyesClosedSprite);
                    break;

                case BlinkPhase.Closed:
                    if (eyesHalfSprite != null)
                    {
                        _blinkPhase = BlinkPhase.OpeningHalf;
                        _blinkTimer = halfBlinkDuration;
                        SetEyeSprite(eyesHalfSprite);
                    }
                    else
                    {
                        FinishSingleBlink();
                    }
                    break;

                case BlinkPhase.OpeningHalf:
                    FinishSingleBlink();
                    break;

                case BlinkPhase.DoubleBlinkGap:
                    _pendingDoubleBlink = false;
                    if (eyesHalfSprite != null)
                    {
                        _blinkPhase = BlinkPhase.ClosingHalf;
                        _blinkTimer = halfBlinkDuration;
                        SetEyeSprite(eyesHalfSprite);
                    }
                    else
                    {
                        _blinkPhase = BlinkPhase.Closed;
                        _blinkTimer = closedBlinkDuration;
                        SetEyeSprite(eyesClosedSprite);
                    }
                    break;
            }
        }

        private void FinishSingleBlink()
        {
            SetEyeSprite(eyesOpenSprite);
            if (_pendingDoubleBlink)
            {
                _blinkPhase = BlinkPhase.DoubleBlinkGap;
                _blinkTimer = 0.11f;
            }
            else
            {
                _blinkPhase = BlinkPhase.Open;
                _blinkTimer = Random.Range(
                    Mathf.Max(0.4f, minBlinkInterval),
                    Mathf.Max(minBlinkInterval + 0.2f, maxBlinkInterval));
            }
        }

        private void SetEyeSprite(Sprite sprite)
        {
            if (eyesImage != null && sprite != null && eyesImage.sprite != sprite)
            {
                eyesImage.sprite = sprite;
            }
        }

        private void UpdateHairSway()
        {
            if (hairBackRect == null) return;

            float wave1 = Mathf.Sin(_animTime * hairSwaySpeed);
            float wave2 = Mathf.Sin(_animTime * hairSecondarySpeed + 1.15f);
            float angle = _baseHairZ + wave1 * hairSwayAngleDeg + wave2 * hairSecondaryAngleDeg;

            hairBackRect.localRotation = Quaternion.Euler(0f, 0f, angle);

            if (hairElasticScale > 0.0001f)
            {
                float stretch = 1f + wave1 * hairElasticScale;
                float squash = 1f - wave1 * (hairElasticScale * 0.5f);
                hairBackRect.localScale = new Vector3(_baseHairScale.x * squash, _baseHairScale.y * stretch, _baseHairScale.z);
            }
        }

        private void UpdateBreathing()
        {
            if (!enableBreathing || portraitRoot == null) return;

            float breath = Mathf.Sin(_animTime * breathSpeed);
            float sy = 1f + breath * breathScaleY;
            float sx = 1f - breath * (breathScaleY * 0.35f);

            portraitRoot.localScale = new Vector3(_baseRootScale.x * sx, _baseRootScale.y * sy, _baseRootScale.z);
            portraitRoot.anchoredPosition = new Vector2(_baseRootPos.x, _baseRootPos.y + breath * breathBobPixels);
        }
    }
}
