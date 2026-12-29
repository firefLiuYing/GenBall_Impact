using GenBall.BattleSystem.AbilityWeapon;
using System;
using GenBall.BattleSystem.Character;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Executors;
using GenBall.Event;
using GenBall.Framework.Entity;
using GenBall.Player;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.BattleSystem.Framework
{
    /// <summary>
    /// Player decision layer driven by IPlayerInputEvents.
    /// Subscribes to discrete input events (Jump, Dash, Fire, etc.) and issues
    /// the corresponding commands to the CommandDispatcherComponent.
    /// Continuous inputs (Move, Rotate) are polled each frame via LogicUpdate.
    ///
    /// Implements IEntityLogicUpdate for frame-based Move/Rotate polling.
    /// </summary>
    public class PlayerDecisionLayer : IDecisionLayer, IEntityLogicUpdate
    {
        private readonly BattleEntity _entity;
        private readonly IPlayerInputEvents _input;
        private CommandDispatcherComponent _dispatcher;

        private readonly float _dashCooldown;
        private readonly float _dashSpeed;
        private float _dashCooldownTimer;

        public CommandDispatcherComponent Dispatcher { get; set; }

        /// <summary>
        /// True while the player is in an interaction mode (e.g., bonfire UI).
        /// When locked, all input handlers and LogicUpdate are short-circuited.
        /// </summary>
        public bool MenuLocked { get; private set; }
        public bool IsInputLocked => MenuLocked || _entity?.Get<GenBall.Enemy.PlayerRestraint>()?.Forced == true;
        public IAbilityWeaponSystem Abilities { get; set; }
        public bool AbilitiesEnabled { get; set; } = true;
        public bool WaitForFireRelease { get; set; }

        public PlayerDecisionLayer(BattleEntity entity, IPlayerInputEvents inputEvents, PlayerConfig config = null)
        {
            _entity = entity;
            _input = inputEvents;
            _dashCooldown = config != null ? config.dashCountdownTime : .5f;
            _dashSpeed = config != null ? config.dashSpeed : 10f;

            // Subscribe to discrete input events
            if (_input != null)
            {
                _input.OnJump += HandleJump;
                _input.OnDash += HandleDash;
                _input.OnFire += HandleFire;
                _input.OnReload += HandleReload;
                _input.OnSwitchWeapon += HandleSwitchWeapon;
                _input.OnInteract += HandleInteract;
                _input.OnScroll += HandleScroll;
                _input.OnAbilitySecondary += HandleAbilitySecondary;
                _input.OnAbilityWheel += HandleAbilityWheel;
                _input.OnAbilitySelect += SelectAbility;
            }

            // Subscribe to input lock events from CEventRouter
            CEventRouter.Instance.Subscribe((int)GlobalEventId.InputLocked, OnInputLocked);
            CEventRouter.Instance.Subscribe((int)GlobalEventId.InputUnlocked, OnInputUnlocked);
        }

        /// <summary>
        /// Unsubscribe from CEventRouter events. Must be called before the layer is discarded.
        /// </summary>
        public void Cleanup()
        {
            if (_input != null)
            {
                _input.OnJump -= HandleJump;
                _input.OnDash -= HandleDash;
                _input.OnFire -= HandleFire;
                _input.OnReload -= HandleReload;
                _input.OnSwitchWeapon -= HandleSwitchWeapon;
                _input.OnInteract -= HandleInteract;
                _input.OnScroll -= HandleScroll;
                _input.OnAbilitySecondary -= HandleAbilitySecondary;
                _input.OnAbilityWheel -= HandleAbilityWheel;
                _input.OnAbilitySelect -= SelectAbility;
            }
            CEventRouter.Instance.Unsubscribe((int)GlobalEventId.InputLocked, OnInputLocked);
            CEventRouter.Instance.Unsubscribe((int)GlobalEventId.InputUnlocked, OnInputUnlocked);
        }

        private void OnInputLocked()
        {
            MenuLocked = true;
            _entity?.Get<WeaponAttackExecutor>()?.Cancel();
        }
        private void OnInputUnlocked() => MenuLocked = false;

        // ================================================================
        // Continuous inputs (polled each frame)
        // ================================================================

        public void LogicUpdate(float deltaTime)
        {
            if (IsInputLocked) return;

            ResolveDispatcher();
            if (_dispatcher == null) return;

            // Continuous commands every frame
            if (_input != null)
            {
                // Even a zero movement command would overwrite the dash velocity.
                if (_dispatcher.ActiveCommand is not DashCommand && !BeingPulled)
                    _dispatcher.Issue(new MoveCommand(Path?.Modify(_entity.transform.position, _input.MoveDirection) ?? _input.MoveDirection));

                // Suppress Rotate when ability wheel is open
                var wheel = _entity?.Get<IWheel>();
                if (wheel == null || !wheel.IsWheeling)
                {
                    _dispatcher.Issue(new RotateCommand(_input.ViewDelta.x, _input.ViewDelta.y));
                }
            }

            // Tick cooldown
            if (_dashCooldownTimer > 0f)
                _dashCooldownTimer -= deltaTime;
        }

        public void MakeDecision(float deltaTime)
        {
            // Kept for compatibility with tests and non-update-driven callers.
            // In production, LogicUpdate drives the per-frame work.
            LogicUpdate(deltaTime);
        }

        // ================================================================
        // Event handlers — discrete inputs
        // ================================================================

        private void HandleJump(ButtonState state)
        {
            if (IsInputLocked) return;
            ResolveDispatcher();
            if (_dispatcher == null) return;

            switch (state)
            {
                case ButtonState.Down:
                    if (IsOnGround())
                    {
                        _dispatcher.IssuePlayerJump(JumpPhase.Start);
                    }
                    break;

                case ButtonState.Up:
                    // Issue cancel to cut jump short (variable height)
                    _dispatcher.IssuePlayerJump(JumpPhase.Cancel);
                    break;
            }
        }

        private void HandleDash(ButtonState state)
        {
            if (IsInputLocked) return;
            ResolveDispatcher();
            if (_dispatcher == null || state != ButtonState.Down) return;
            if (_dashCooldownTimer > 0f || Abilities?.IsSwitching == true ||
                _entity?.Get<WeaponAttackExecutor>()?.IsSwitching == true) return;

            var dir = _input.MoveDirection.normalized;
            if (dir == Vector3.zero)
            {
                var facing = Camera.main ? Camera.main.transform.forward : Vector3.forward;
                dir = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
                if (dir == Vector3.zero) dir = Vector3.forward;
            }

            _dispatcher.Issue(new DashCommand(dir, _dashSpeed));
            if (_dispatcher.ActiveCommand is DashCommand) _dashCooldownTimer = _dashCooldown;
        }

        private void HandleFire(ButtonState state)
        {
            if (state == ButtonState.Up) WaitForFireRelease = false;
            if (WaitForFireRelease || Abilities?.IsSwitching == true) return;
            if (IsInputLocked) return;
            ResolveDispatcher();
            if (_dispatcher == null) return;
            _dispatcher.Issue(new AttackCommand(0, state, isPlayerFire: true));
        }

        private void HandleReload(ButtonState state)
        {
            if (IsInputLocked || Abilities?.IsSwitching == true || Abilities?.IsAnyActive == true) return;
            ResolveDispatcher();
            if (_dispatcher == null || state != ButtonState.Down) return;
            _dispatcher.Issue(new ReloadCommand());
        }

        private void HandleSwitchWeapon(ButtonState state)
        {
            if (IsInputLocked || Abilities?.IsSwitching == true || Abilities?.IsAnyActive == true) return;
            ResolveDispatcher();
            if (_dispatcher == null || state != ButtonState.Down) return;
            if (_entity?.Get<WeaponAttackExecutor>()?.CanSwitch == false) return;
            _dispatcher.Issue(new SwitchWeaponCommand());
        }

        private void HandleInteract()
        {
            if (IsInputLocked) return;
            ResolveDispatcher();
            if (_dispatcher == null) return;
            _dispatcher.Issue(new InteractCommand(InteractAction.Trigger));
        }

        private void HandleScroll(float delta)
        {
            if (IsInputLocked) return;
            ResolveDispatcher();
            if (_dispatcher == null || delta == 0) return;
            _dispatcher.Issue(new InteractCommand(
                delta > 0 ? InteractAction.Next : InteractAction.Previous));
        }

        private void HandleAbilitySecondary(ButtonState state)
        {
            if (IsInputLocked || !AbilitiesEnabled) return;
            ResolveDispatcher();
            if (_dispatcher == null) return;
            if (Abilities == null || (Abilities.IsAnyActive && !Abilities.IsSwitching))
                _dispatcher.Issue(new AbilitySecondaryCommand(state));
        }

        internal PathGun Path { get; set; }
        internal bool BeingPulled { get; set; }

        private void SelectAbility(AbilityWeaponId id)
        {
            if (IsInputLocked || !AbilitiesEnabled || Abilities == null || Abilities.IsSwitching) return;
            ResolveDispatcher();
            if (_dispatcher == null || _dispatcher.ActiveCommand is DashCommand or StunCommand) return;
            if (Abilities.ActiveWeaponId == id) Abilities.DeactivateWeapon();
            else Abilities.ActivateWeapon(id);
        }

        private void HandleAbilityWheel(ButtonState state)
        {
            if (IsInputLocked || !AbilitiesEnabled) return;
            ResolveDispatcher();
            if (_dispatcher == null || _dispatcher.ActiveCommand is DashCommand or StunCommand) return;

            // Tab returns any equipped ability or equips the stack gun.
            if (Abilities != null)
            {
                if (state != ButtonState.Down || Abilities.IsSwitching) return;
                if (Abilities.IsAnyActive) Abilities.DeactivateWeapon();
                else Abilities.ActivateWeapon(AbilityWeaponId.StackGun);
                return;
            }

            if (state == ButtonState.Down)
            {
                _dispatcher.Issue(new WheelCommand(WheelAction.Open));
            }
            else if (state == ButtonState.Up)
            {
                _dispatcher.Issue(new WheelCommand(WheelAction.Confirm));
            }
        }

        // ================================================================
        // Helpers
        // ================================================================

        private void ResolveDispatcher()
        {
            if (_dispatcher == null)
                _dispatcher = Dispatcher ?? _entity?.Get<CommandDispatcherComponent>();
        }

        private bool IsOnGround()
        {
            var groundDetect = _entity?.Get<ICharacterGroundDetect>();
            if (groundDetect != null) return groundDetect.IsOnGround;

            return _entity?.GetComponentInChildren<ICharacterGroundDetect>()?.IsOnGround ?? true;
        }
    }
}
