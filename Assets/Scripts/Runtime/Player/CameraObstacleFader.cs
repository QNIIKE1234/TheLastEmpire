using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    public class CameraObstacleFader : MonoBehaviour
    {
        [Header("Fading Settings")]
        [SerializeField] private float targetAlpha = 0.25f; // Fade down to 25% opacity
        [SerializeField] private float fadeSpeed = 5f;       // Transition speed
        [SerializeField] private LayerMask checkLayers = ~0; // Cast against all layers

        private Transform _playerTransform;
        private readonly Dictionary<Renderer, FadedObject> _fadedObjects = new Dictionary<Renderer, FadedObject>();

        // Pre-allocated zero-GC buffers
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[32];
        private readonly List<Renderer> _rendererBuffer = new List<Renderer>(32);
        private readonly List<Renderer> _activeRenderersBuffer = new List<Renderer>(32);
        private readonly List<Renderer> _toRemoveBuffer = new List<Renderer>(32);

        private void Start()
        {
            FindPlayer();
        }

        private void FindPlayer()
        {
            PlayerController player = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (player != null)
            {
                _playerTransform = player.transform;
            }
        }

        private void LateUpdate()
        {
            if (_playerTransform == null)
            {
                FindPlayer();
                if (_playerTransform == null) return;
            }

            // Raycast from camera to player (zero-GC NonAlloc)
            Vector3 camPos = transform.position;
            Vector3 playerPos = _playerTransform.position + new Vector3(0f, 0.8f, 0f);
            Vector3 dir = playerPos - camPos;
            float distance = dir.magnitude;
            if (distance <= 0.01f) return;

            foreach (var pair in _fadedObjects)
            {
                if (pair.Value != null)
                {
                    pair.Value.isTargeted = false;
                }
            }

            int hitCount = Physics.RaycastNonAlloc(camPos, dir / distance, _hitBuffer, distance, checkLayers, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hitCount; h++)
            {
                Collider col = _hitBuffer[h].collider;
                if (col == null || col.isTrigger) continue;
                if (col.CompareTag("Player") || col.CompareTag("Enemy") || col.CompareTag("Ground")) continue;

                Transform rootHit = _hitBuffer[h].transform;
                if (rootHit.parent != null && rootHit.parent.name == "GeneratedEnvironment")
                {
                    // Keep rootHit
                }
                else if (rootHit.parent != null && rootHit.parent.parent != null && rootHit.parent.parent.name == "GeneratedEnvironment")
                {
                    rootHit = rootHit.parent;
                }

                _rendererBuffer.Clear();
                rootHit.GetComponentsInChildren(true, _rendererBuffer);
                for (int r = 0; r < _rendererBuffer.Count; r++)
                {
                    Renderer rend = _rendererBuffer[r];
                    if (rend == null || !rend.enabled) continue;

                    if (!_fadedObjects.TryGetValue(rend, out FadedObject faded))
                    {
                        faded = new FadedObject(rend);
                        _fadedObjects[rend] = faded;
                    }
                    faded.isTargeted = true;
                }
            }

            if (_fadedObjects.Count == 0) return;

            _toRemoveBuffer.Clear();
            _activeRenderersBuffer.Clear();
            foreach (var key in _fadedObjects.Keys)
            {
                _activeRenderersBuffer.Add(key);
            }

            for (int i = 0; i < _activeRenderersBuffer.Count; i++)
            {
                Renderer rend = _activeRenderersBuffer[i];
                FadedObject faded = _fadedObjects[rend];
                if (rend == null || faded == null)
                {
                    faded?.DestroyClonedMaterials();
                    _toRemoveBuffer.Add(rend);
                    continue;
                }

                float target = faded.isTargeted ? targetAlpha : 1.0f;
                float newAlpha = Mathf.MoveTowards(faded.currentAlpha, target, Time.deltaTime * fadeSpeed);

                if (Mathf.Abs(faded.currentAlpha - newAlpha) > 0.001f)
                {
                    faded.ApplyAlpha(newAlpha);
                }

                if (!faded.isTargeted && faded.currentAlpha >= 0.995f)
                {
                    // Restore original sharedMaterials and destroy cloned fade materials so SRP Batcher & VRAM stay clean!
                    faded.CleanUp();
                    _toRemoveBuffer.Add(rend);
                }
            }

            for (int i = 0; i < _toRemoveBuffer.Count; i++)
            {
                _fadedObjects.Remove(_toRemoveBuffer[i]);
            }
        }

        private void OnDestroy()
        {
            foreach (var pair in _fadedObjects)
            {
                pair.Value?.CleanUp();
            }
            _fadedObjects.Clear();
        }

        private class FadedObject
        {
            public readonly Renderer renderer;
            private readonly Material[] _originalSharedMaterials;
            private readonly Material[] _clonedMaterials;
            private readonly Color[] _originalColors;
            private bool _cleanedUp = false;

            public float currentAlpha = 1.0f;
            public bool isTargeted = false;

            public FadedObject(Renderer rend)
            {
                renderer = rend;
                _originalSharedMaterials = rend.sharedMaterials;
                int count = _originalSharedMaterials != null ? _originalSharedMaterials.Length : 0;
                _clonedMaterials = new Material[count];
                _originalColors = new Color[count];

                for (int i = 0; i < count; i++)
                {
                    Material src = _originalSharedMaterials[i];
                    if (src == null) continue;

                    Material clone = new Material(src);
                    clone.SetFloat("_Surface", 1f);
                    clone.SetFloat("_Blend", 0f);
                    clone.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    clone.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    clone.SetInt("_ZWrite", 0);
                    clone.DisableKeyword("_ALPHATEST_ON");
                    clone.EnableKeyword("_ALPHABLEND_ON");
                    clone.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry + 100;

                    _clonedMaterials[i] = clone;
                    _originalColors[i] = src.HasProperty("_BaseColor")
                        ? src.GetColor("_BaseColor")
                        : (src.HasProperty("_Color") ? src.color : Color.white);
                }

                if (count > 0)
                {
                    rend.sharedMaterials = _clonedMaterials;
                }
            }

            public void ApplyAlpha(float alpha)
            {
                currentAlpha = alpha;
                for (int i = 0; i < _clonedMaterials.Length; i++)
                {
                    Material mat = _clonedMaterials[i];
                    if (mat == null) continue;

                    Color col = _originalColors[i];
                    col.a = _originalColors[i].a * alpha;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", col);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        mat.color = col;
                    }
                }
            }

            public void CleanUp()
            {
                if (_cleanedUp) return;
                _cleanedUp = true;

                if (renderer != null && _originalSharedMaterials != null)
                {
                    renderer.sharedMaterials = _originalSharedMaterials;
                }
                DestroyClonedMaterials();
            }

            public void DestroyClonedMaterials()
            {
                if (_clonedMaterials == null) return;
                for (int i = 0; i < _clonedMaterials.Length; i++)
                {
                    if (_clonedMaterials[i] != null)
                    {
                        Destroy(_clonedMaterials[i]);
                        _clonedMaterials[i] = null;
                    }
                }
            }
        }
    }
}
