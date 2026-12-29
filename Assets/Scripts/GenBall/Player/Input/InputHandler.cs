using System;
using GenBall.GameCamera;
using GenBall.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using Yueyn.Main;

namespace GenBall.Player.Input
{
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private float jumpBufferedTime = 0.01f;
        public Vector3 MoveDirection
        {
            get
            {
                var camera = _cameraSystem?.MainCamera;
                var forward = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : Vector3.forward;
                return forward * _moveInput.y + Vector3.Cross(Vector3.up, forward) * _moveInput.x;
            }
        }
        public Vector2 ViewDelta { get; private set; }
        public bool IsJumpPressed{get; private set;}
        public float JumpHoldTime{get; private set;}
        public bool IsDashPressed { get; private set; }
        public bool IsFirePressed { get; set; }
        public bool IsReloadPressed { get; set; }
        public bool IsSwitchWeaponPressed { get; set; }

        public event Action<ButtonState> OnJump;
        public event Action<ButtonState> OnDash;
        public event Action<ButtonState> OnFire;
        public event Action<ButtonState> OnReload;
        public event Action<ButtonState> OnSwitchWeapon;
        public event Action<ButtonState> OnAbilitySecondary;
        public event Action<ButtonState> OnAbilityWheel;
        public event Action<BattleSystem.AbilityWeapon.AbilityWeaponId> OnAbilitySelect;

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || Time.timeScale == 0) return;
            if (keys.digit2Key.wasPressedThisFrame) OnAbilitySelect?.Invoke(BattleSystem.AbilityWeapon.AbilityWeaponId.Grapple);
            else if (keys.digit3Key.wasPressedThisFrame) OnAbilitySelect?.Invoke(BattleSystem.AbilityWeapon.AbilityWeaponId.Path);
        }
        public bool IsAbilitySecondaryPressed { get; set; }
        public bool IsAbilityWheelPressed { get; set; }

        private Vector2 _moveInput;
        private ICameraSystem _cameraSystem;

        public void OnDashInputChange(InputAction.CallbackContext context)
        {
            IsDashPressed = (context.phase == InputActionPhase.Started);
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                InputActionPhase.Performed => ButtonState.Hold,
                _ => ButtonState.None
            };
            OnDash?.Invoke(state);
        }
        public void OnMoveInputChange(InputAction.CallbackContext context)
        {
            _moveInput = context.ReadValue<Vector2>().normalized;
        }

        private float _lastJumpTime=-100f;
        InputActionPhase _jumpInputActionPhase;
        public void OnJumpInputChange(InputAction.CallbackContext context)
        {
            switch (context.phase)
            {
                case InputActionPhase.Started:
                    IsJumpPressed=true;
                    _lastJumpTime=Time.time;
                    JumpHoldTime = 0f;
                    break;
                case InputActionPhase.Canceled:
                    IsJumpPressed=false;
                    break;
                default:
                    break;
            }
            _jumpInputActionPhase=context.phase;
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                InputActionPhase.Performed => ButtonState.Hold,
                _ => ButtonState.None
            };
            OnJump?.Invoke(state);
        }
        public Action OnInteract;
        public void OnInteractInputChange(InputAction.CallbackContext context)
        {
            if (context.phase == InputActionPhase.Started)
            {
                OnInteract?.Invoke();
            }
        }

        public void OnFireInputChange(InputAction.CallbackContext context)
        {
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                InputActionPhase.Performed => ButtonState.Hold,
                _ => ButtonState.None
            };
            IsFirePressed = (state != ButtonState.None && state != ButtonState.Up);
            OnFire?.Invoke(state);
        }

        public void OnReloadInputChange(InputAction.CallbackContext context)
        {
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                _ => ButtonState.None
            };
            IsReloadPressed = (state == ButtonState.Down);
            OnReload?.Invoke(state);
        }

        public void OnSwitchWeaponInputChange(InputAction.CallbackContext context)
        {
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                _ => ButtonState.None
            };
            IsSwitchWeaponPressed = (state == ButtonState.Down);
            OnSwitchWeapon?.Invoke(state);
        }

        public void OnAbilitySecondaryInputChange(InputAction.CallbackContext context)
        {
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                InputActionPhase.Performed => ButtonState.Hold,
                _ => ButtonState.None
            };
            IsAbilitySecondaryPressed = (state != ButtonState.None && state != ButtonState.Up);
            OnAbilitySecondary?.Invoke(state);
        }

        public void OnAbilityWheelInputChange(InputAction.CallbackContext context)
        {
            var state = context.phase switch
            {
                InputActionPhase.Started => ButtonState.Down,
                InputActionPhase.Canceled => ButtonState.Up,
                _ => ButtonState.None
            };
            IsAbilityWheelPressed = (state == ButtonState.Down);
            OnAbilityWheel?.Invoke(state);
        }

        public Action<float> OnScrollChange;
        public void OnScrollInputChange(InputAction.CallbackContext context)
        {
            if (context.phase == InputActionPhase.Started)
            {
                OnScrollChange?.Invoke(context.ReadValue<Vector2>().y);
            }
        }
        private void Awake()
        {
            _cameraSystem = SystemRepository.Instance.GetSystem<ICameraSystem>();
        }

        private void FixedUpdate()
        {
            if (IsJumpPressed)
            {
                JumpHoldTime+=Time.fixedDeltaTime;
            }
        }

        public bool ConsumeBufferedJump()
        {
            // Debug.Log($"{Time.time - _lastJumpTime}");
            if (Time.time - _lastJumpTime <= jumpBufferedTime)
            {
                return true;
            }
            return false;
        }

        public Action<Vector2> OnViewInputChange;
        public void OnLookInputChange(InputAction.CallbackContext context)
        {
            var input = context.ReadValue<Vector2>();
            ViewDelta = input;
            OnViewInputChange?.Invoke(input);
        }
    }
}
