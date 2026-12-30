using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Управляет визуалом лука: сгибает дуги и натягивает тетиву существующим
    /// клипом PT_Bow_01_anim, а также показывает стрелу на тетиве во время натяжения.
    /// </summary>
    public class BowVisual : MonoBehaviour
    {
        [Header("Bow Draw")]
        [SerializeField] private AnimationClip drawClip;
        [Tooltip("Момент клипа (секунды), соответствующий максимальному сгибанию дуг")]
        [SerializeField] private float maxDrawClipTime = 0.63f;
        [Tooltip("Локальное положение кости тетивы в покое (из клипа)")]
        [SerializeField] private Vector3 stringRestLocal = new Vector3(-0.0257f, -0.2344f, 0f);
        [Tooltip("Локальное положение кости тетивы при полном натяжении клипа")]
        [SerializeField] private Vector3 stringFullLocal = new Vector3(-0.104f, -0.907f, 0f);
        [Tooltip("Доля полного хода тетивы из клипа (чтобы лук не вытягивался слишком далеко)")]
        [Range(0.1f, 1f)]
        [SerializeField] private float stringPullScale = 0.65f;

        [Header("Arrow")]
        [SerializeField] private GameObject heldArrowPrefab;
        [SerializeField] private float arrowScale = 1.4f;

        private Transform _stringBone;
        private GameObject _heldArrow;
        private float _lastTension = -1f;

        public Vector3 NockLocalPosition { get; private set; } = new Vector3(-0.23f, 0f, 0f);

        private void Awake()
        {
            CacheStringBone();
        }

        private void OnEnable()
        {
            SetTension(0f, false);
        }

        private void CacheStringBone()
        {
            if (_stringBone != null) return;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PT_bow_01_string")
                {
                    _stringBone = t;
                    break;
                }
            }
        }

        public void SetTension(float tension, bool showArrow)
        {
            CacheStringBone();
            float t = Mathf.Clamp01(tension);

            if (drawClip != null && (!Mathf.Approximately(t, _lastTension) || _lastTension < 0f))
            {
                float clipTime = Mathf.Lerp(0f, Mathf.Min(maxDrawClipTime, drawClip.length), t);
                drawClip.SampleAnimation(gameObject, clipTime);
                // Дуги сгибаем по клипу, но ход тетивы ограничиваем разумной длиной натяжения.
                if (_stringBone != null)
                    _stringBone.localPosition = Vector3.Lerp(stringRestLocal, stringFullLocal, t * stringPullScale);
                _lastTension = t;
            }

            if (_stringBone != null)
                NockLocalPosition = transform.InverseTransformPoint(_stringBone.position);
            else
                NockLocalPosition = new Vector3(Mathf.Lerp(-0.23f, -0.88f, t) * stringPullScale, 0f, 0f);

            if (showArrow)
            {
                EnsureHeldArrow();
                if (_heldArrow != null)
                {
                    _heldArrow.transform.SetParent(transform, false);
                    _heldArrow.transform.localPosition = NockLocalPosition;
                    // Ось +Z стрелы направлена по оси +X лука (направление выстрела).
                    _heldArrow.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
                    _heldArrow.transform.localScale = Vector3.one * Mathf.Max(0.01f, arrowScale);
                    if (!_heldArrow.activeSelf) _heldArrow.SetActive(true);
                }
            }
            else if (_heldArrow != null && _heldArrow.activeSelf)
            {
                _heldArrow.SetActive(false);
            }
        }

        private void EnsureHeldArrow()
        {
            if (_heldArrow != null || heldArrowPrefab == null) return;
            _heldArrow = Instantiate(heldArrowPrefab, transform);
            _heldArrow.name = "HeldArrow";
            foreach (Collider col in _heldArrow.GetComponentsInChildren<Collider>(true))
                col.enabled = false;
            foreach (Rigidbody body in _heldArrow.GetComponentsInChildren<Rigidbody>(true))
                Destroy(body);
            foreach (Animator anim in _heldArrow.GetComponentsInChildren<Animator>(true))
                anim.enabled = false;
        }

        public Vector3 GetArrowWorldPosition()
        {
            if (_heldArrow != null && _heldArrow.activeInHierarchy)
                return _heldArrow.transform.position;
            return transform.TransformPoint(NockLocalPosition);
        }

        public Quaternion GetArrowWorldRotation()
        {
            if (_heldArrow != null && _heldArrow.activeInHierarchy)
                return _heldArrow.transform.rotation;
            return transform.rotation * Quaternion.LookRotation(Vector3.right, Vector3.up);
        }
    }
}
