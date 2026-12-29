using GenBall.BattleSystem.AbilityWeapon;
using GenBall.BattleSystem.Command;
using GenBall.Player;

namespace GenBall.BattleSystem.Executors
{
    public class AbilityWeaponExecutor : IAttack, IAbilitySecondary
    {
        private IAbilityWeapon _activeWeapon;

        public void SetActiveWeapon(IAbilityWeapon weapon) => _activeWeapon = weapon;
        // The stack gun fires one projection per press, with no held attack.
        public bool IsAttacking => false;

        public void Attack(AttackCommand cmd) => _activeWeapon?.HandlePrimary(cmd.TriggerState);

        public void AbilitySecondary(AbilitySecondaryCommand cmd) => _activeWeapon?.HandleSecondary(cmd.TriggerState);

        public void CancelAbilitySecondary() { }

        public void Cancel() => _activeWeapon?.HandlePrimary(ButtonState.Up);
    }
}
