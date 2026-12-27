using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GenBall.Enemy.Editors
{
    public class EnemyConfigReferenceEditorTests
    {
        private const string Path = "Assets/AssetBundles/Common/Orbis/NormalOrbis/Prefab/NormalOrbis.prefab";

        [Test]
        public void NormalOrbis_HasWorkingAttackAndOneUnambiguousModel()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            var enemy = root.GetComponent<EnemyConfigReference>();
            Assert.That(EnemyConfigReferenceEditor.CheckAttack(enemy), Is.Null);
            Assert.That(EnemyConfigReferenceEditor.CheckModel(root.transform, enemy.VisualRoot), Is.Null);
            Assert.That(EnemyConfigReferenceEditor.FindUniqueModel(root.transform), Is.EqualTo(enemy.VisualRoot));
            Assert.That(EnemyConfigReferenceEditor.CheckModel(root.transform, root.transform), Is.Not.Null);
            Assert.That(EnemyConfigReferenceEditor.CheckModel(root.transform, root.transform.Find("Colliders")),
                Does.Contain("碰撞体"));
        }

        [Test]
        public void AutoBinding_NeverGuessesBetweenTwoEligibleModels()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            var model = prefab.GetComponent<EnemyConfigReference>().VisualRoot;
            var root = new GameObject("TestRoot");
            try
            {
                Object.Instantiate(model, root.transform);
                Object.Instantiate(model, root.transform);
                Assert.That(EnemyConfigReferenceEditor.FindUniqueModel(root.transform), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
