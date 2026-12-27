using UnityEngine;

namespace GenBall.Map
{
    /// <summary>
    /// Optional per-scene metadata component.
    /// Place on a GameObject in the scene to set a custom display name for baking.
    /// </summary>
    public class SceneConfig : MonoBehaviour
    {
        [SerializeField, Tooltip("烘焙到场景配置中的名称。留空时使用场景文件名。")]
        private string displayName;
        [SerializeField, Tooltip("新游戏的出生点。可直接拖入本场景中还没有分配编号的存档点。")]
        private SavePointConfig defaultSpawn;
        public string DisplayName => displayName;
        public SavePointConfig DefaultSpawn => defaultSpawn;
    }
}
