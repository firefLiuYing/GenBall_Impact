namespace GenBall.UI
{
    public enum BonfireMenuAction
    {
        Rest,
        Loadout,
        SkillTree,
        Accessory,
    }

    public class BonfireMenuItemData
    {
        public string Label;
        public BonfireMenuAction Action;
        public bool IsEnabled;
    }
}
