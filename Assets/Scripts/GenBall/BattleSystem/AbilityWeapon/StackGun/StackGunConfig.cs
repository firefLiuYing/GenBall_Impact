namespace GenBall.BattleSystem.AbilityWeapon.StackGun
{
    public class StackGunConfig : IAbilityWeaponConfig
    {
        public AbilityWeaponId Id => AbilityWeaponId.StackGun;
        public float CooldownSeconds => 10f;
        public string DisplayName => "匣纳之枪";
        public string IconResourcePath => "Assets/AssetBundles/UI/MainHud/Sprites/New/HalfHeart@4x.png";

        public string PrefabPath => Weapons.Factory.WeaponEntityFactory.PrefabPath(Weapons.WeaponId.PulseCannon);
        public string ModelPath => "Model";

        public int MaxCapacity => 2;
        public float AbsorbRadius => 10f;
        public float AbsorbAngle => 60f;
        public float ProjectileSpeed => 22f;
        public float ProjectileLifetime => 1.5f;
        public int BaseDamage => 100;
    }
}
