using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Animation
{
    /// <summary>
    /// Переключает состояния WolfAnimator (Idle / Walk / Lie) в Play Mode.
    /// Автодемо по умолчанию: Idle -> Walk -> лёг/лежит -> встал -> Idle.
    /// Клавиши: 1 — Idle, 2 — Walk, 3 — лечь/встать, 4 — полная последовательность, 5 — вкл/выкл автодемо.
    /// </summary>
    [DisallowMultipleComponent]
    public class WolfAnimationDriver : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string lyingParameter = "Lying";
        [SerializeField] private string fullSequenceTrigger = "PlayFullSequence";

        [Header("Автодемо (Play Mode)")]
        [SerializeField] private bool autoDemo = true;
        [SerializeField] private float idleDuration = 3f;
        [SerializeField] private float walkDuration = 4f;
        [SerializeField] private float lieDuration = 4f;
        [SerializeField] private float getUpWait = 1.6f;

        private int _stage;
        private float _stageTime;
        private bool _isLying;

        public bool IsAutoDemo => autoDemo;

        private void Reset()
        {
            animator = GetComponent<Animator>();
        }

        private void Start()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (autoDemo) StartAutoDemo();
            else SetIdle();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) { autoDemo = false; SetIdle(); }
                if (kb.digit2Key.wasPressedThisFrame) { autoDemo = false; SetWalk(); }
                if (kb.digit3Key.wasPressedThisFrame) { autoDemo = false; SetLying(!_isLying); }
                if (kb.digit4Key.wasPressedThisFrame) { autoDemo = false; PlayFullSequence(); }
                if (kb.digit5Key.wasPressedThisFrame)
                {
                    autoDemo = !autoDemo;
                    _stage = 0;
                    _stageTime = 0f;
                    if (autoDemo) StartAutoDemo();
                    else SetIdle();
                }
            }

            if (!autoDemo) return;

            _stageTime += Time.deltaTime;
            switch (_stage)
            {
                case 0:
                    if (_stageTime >= idleDuration)
                    {
                        SetWalk();
                        _stage = 1;
                        _stageTime = 0f;
                    }
                    break;
                case 1:
                    if (_stageTime >= walkDuration)
                    {
                        SetLying(true);
                        _stage = 2;
                        _stageTime = 0f;
                    }
                    break;
                case 2:
                    if (_stageTime >= lieDuration)
                    {
                        SetLying(false);
                        _stage = 3;
                        _stageTime = 0f;
                    }
                    break;
                case 3:
                    if (_stageTime >= getUpWait)
                    {
                        _stage = 0;
                        _stageTime = 0f;
                        SetIdle();
                    }
                    break;
            }
        }

        public void SetIdle()
        {
            SetSpeed(0f);
            SetLying(false);
        }

        public void SetWalk()
        {
            SetLying(false);
            SetSpeed(1f);
        }

        public void SetLying(bool lying)
        {
            _isLying = lying;
            if (animator == null) return;
            animator.SetFloat(speedParameter, 0f);
            animator.SetBool(lyingParameter, lying);
        }

        public void PlayFullSequence()
        {
            if (animator == null) return;
            animator.SetFloat(speedParameter, 0f);
            animator.SetBool(lyingParameter, false);
            animator.SetTrigger(fullSequenceTrigger);
        }

        private void SetSpeed(float value)
        {
            if (animator != null) animator.SetFloat(speedParameter, value);
        }

        private void StartAutoDemo()
        {
            _stage = 0;
            _stageTime = 0f;
            SetIdle();
        }
    }
}
