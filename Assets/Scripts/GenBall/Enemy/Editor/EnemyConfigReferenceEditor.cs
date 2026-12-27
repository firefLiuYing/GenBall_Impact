using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy.Attack;
using UnityEditor;
using UnityEngine;

namespace GenBall.Enemy.Editors
{
    [CustomEditor(typeof(EnemyConfigReference))]
    public sealed class EnemyConfigReferenceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var enemy = (EnemyConfigReference)target;
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("config"), new GUIContent("战斗参数"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("aiConfig"), new GUIContent("行为配置"));
            var model = serializedObject.FindProperty("visualRoot");
            EditorGUILayout.PropertyField(model, new GUIContent("变形与预警模型", "拖入直接挂有外壳 Renderer 的子节点。"));
            var problem = CheckModel(enemy.transform, model.objectReferenceValue as Transform);
            if (problem != null)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Warning);
                var candidate = FindUniqueModel(enemy.transform);
                if (candidate && GUILayout.Button($"使用模型「{candidate.name}」"))
                    model.objectReferenceValue = candidate;
            }
            serializedObject.ApplyModifiedProperties();

            var error = CheckAttack(enemy);
            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Error);
            var config = enemy.Config;
            if (!config) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("扑击预览", EditorStyles.boldLabel);
            if (error == null)
            {
                EditorGUILayout.LabelField("预备 → 升空 → 锁向", $"{config.preparationTime:0.##} 秒 → " +
                    $"≤ {EnemyDashExecutor.FlyMaxTime:0.##} 秒 → {config.chargingTime:0.##} 秒");
                EditorGUILayout.LabelField("预警间隔 / 落地恢复",
                    $"{config.attackSpacing:0.##} 秒 / {config.landingRecovery:0.##} 秒");
                EditorGUILayout.HelpBox(
                    $"锁向后不再跟踪。Scene 视图中橙圈为扑击距离 {config.attackRange:0.##} 米，" +
                    $"蓝圈为默认感知距离 {config.detectRange:0.##} 米。刷怪点可覆盖感知距离。", MessageType.Info);
            }
            if (GUILayout.Button("查看战斗参数（所有引用此资产的敌人共用）"))
                Selection.activeObject = config;
        }

        internal static string CheckModel(Transform root, Transform model)
        {
            if (!model || model == root || !model.IsChildOf(root))
                return "选择当前敌人的模型子节点，例如 Model。缩放敌人根节点会改变碰撞范围。";
            if (model.GetComponentInChildren<Collider>(true) || model.GetComponentInChildren<Rigidbody>(true))
                return "模型包含碰撞体或刚体。请把物理组件放在模型层级之外，再选择显示节点。";
            for (var node = model; node != root; node = node.parent)
                if (!node.gameObject.activeSelf)
                    return $"请先启用模型路径中的「{node.name}」。";
            var renderer = model.GetComponent<Renderer>();
            if (!renderer || !renderer.enabled)
                return "预警会写入所选节点自身的 Renderer。请选择已启用渲染器的外壳节点。";
            foreach (var material in renderer.sharedMaterials)
                if (material && material.HasProperty("_Alert")) return null;
            return "模型材质缺少 _Alert 属性，扑击前无法变色。可参考 OrbisShell 材质。";
        }

        internal static Transform FindUniqueModel(Transform root)
        {
            Transform candidate = null;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (CheckModel(root, renderer.transform) != null) continue;
                if (candidate) return null;
                candidate = renderer.transform;
            }
            return candidate;
        }

        internal static string CheckAttack(EnemyConfigReference enemy)
        {
            var c = enemy.Config;
            if (!c || !enemy.AiConfig)
                return "拖入战斗参数和行为配置，避免生成时回退到默认行为。";
            if (!enemy.GetComponent<RigidbodyMover>() || !EnemyDashExecutor.FindBody(enemy))
                return "根节点需要 RigidbodyMover，并需要启用的实体 SphereCollider。屏障和触发器不能用作球体。";
            if (!enemy.GetComponentInChildren<AttackTrigger>() || !enemy.GetComponentInChildren<Barrier>())
                return "缺少有效的 AttackTrigger 或 Barrier 子组件，生成敌人时不会装配扑击。";
            if (c.attackRange <= 0 || c.dashSpeed <= 0 || c.detectRange <= 0)
                return "请将战斗参数中的攻击距离、冲锋速度和默认感知距离设为正值。";
            if (c.preparationTime < 0 || c.chargingTime < 0 || c.flyAccelTime <= 0 ||
                c.attackSpacing < 0 || c.landingRecovery < 0)
                return "升空加速时间必须大于 0。预备、锁向、攻击间隔和落地恢复时间不能为负。";
            if (c.squashRatio <= 0 || c.stretchRatio <= 0 || c.squashStretchRecoverySpeed <= 0)
                return "挤压比例、拉伸比例和形变恢复速度必须大于 0。";
            return null;
        }

        private void OnSceneGUI()
        {
            var enemy = (EnemyConfigReference)target;
            var config = enemy.Config;
            if (!config || UnityEngine.Event.current.type != EventType.Repaint) return;
            using (new Handles.DrawingScope(new Color(.25f, .75f, 1f)))
                Handles.DrawWireDisc(enemy.transform.position, Vector3.up, Mathf.Max(0, config.detectRange));
            using (new Handles.DrawingScope(new Color(1f, .48f, .12f)))
                Handles.DrawWireDisc(enemy.transform.position, Vector3.up, Mathf.Max(0, config.attackRange));
        }
    }
}
