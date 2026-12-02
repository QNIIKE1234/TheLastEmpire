using UnityEngine;

namespace TheLastEmpire
{
    /// <summary>
    /// WorldMarkerAnimator — Lightweight floating bob + spin animation for 3D world markers
    /// (Arrow, Exclamation !, Question ?). Strictly visual, zero physics or network side-effects.
    /// </summary>
    public class WorldMarkerAnimator : MonoBehaviour
    {
        [Header("Floating Bob")]
        [SerializeField] private bool enableBob = true;
        [SerializeField] private float bobAmplitude = 0.14f;
        [SerializeField] private float bobSpeed = 2.8f;

        [Header("Rotation")]
        [SerializeField] private bool enableSpin = true;
        [SerializeField] private float spinSpeed = 70f;
        [SerializeField] private bool faceCamera = false;

        private Vector3 _baseLocalPos;
        private float _phaseOffset;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        private void OnEnable()
        {
            _baseLocalPos = transform.localPosition;
        }

        private void Update()
        {
            if (enableBob)
            {
                float yOffset = Mathf.Sin(Time.time * bobSpeed + _phaseOffset) * bobAmplitude;
                transform.localPosition = new Vector3(_baseLocalPos.x, _baseLocalPos.y + yOffset, _baseLocalPos.z);
            }

            if (faceCamera)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 lookDir = cam.transform.position - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.LookRotation(lookDir.normalized);
                    }
                }
            }
            else if (enableSpin)
            {
                transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            }
        }
    }
}
