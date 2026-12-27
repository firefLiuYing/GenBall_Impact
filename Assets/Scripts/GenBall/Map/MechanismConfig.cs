using UnityEngine;

namespace GenBall.Map
{
    [PlaceableCategory("Mechanism", "机关/可交互物", 30)]
    public class MechanismConfig : MonoBehaviour, IScenePlaceable
    {
        [SerializeField] private string mechanismName = "New Mechanism";
        [SerializeField] private string mechanismType;
        [SerializeField, HideInInspector] private int id = -1;

        public int Id { get => id; set => id = value; }
        public string DisplayLabel => mechanismName;
        public string Category => "Mechanism";
        public Transform Anchor => transform;
        public bool IsDynamic => false;

        public object BakeToConfigData() => new MechanismData
        {
            id = id,
            mechanismName = mechanismName,
            mechanismType = mechanismType,
            position = transform.position,
            rotation = transform.rotation,
            customDataJson = null,
        };

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(mechanismType)) return "请填写机关类型。交互行为需要单独挂载脚本。";
            return null;
        }
    }
}
