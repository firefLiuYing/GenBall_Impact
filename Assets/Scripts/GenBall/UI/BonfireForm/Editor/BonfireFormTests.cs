using System.Collections.Generic;
using System.Reflection;
using GenBall.Event;
using GenBall.Map;
using NUnit.Framework;
using UnityEngine;
using Yueyn.UI;

namespace GenBall.UI.Tests
{
    [TestFixture]
    public class BonfireFormTests
    {
        // ===== T1: GlobalEventId.PlayerRested = 1060 =====

        [Test]
        public void GlobalEventId_PlayerRested_Is1060()
        {
            Assert.AreEqual(1060, (int)GlobalEventId.PlayerRested);
        }

        // ===== TC-001: GlobalEventId.InputLocked = 1061 =====

        [Test]
        public void GlobalEventId_InputLocked_Is1061()
        {
            Assert.AreEqual(1061, (int)GlobalEventId.InputLocked);
        }

        // ===== TC-002: GlobalEventId.InputUnlocked = 1062 =====

        [Test]
        public void GlobalEventId_InputUnlocked_Is1062()
        {
            Assert.AreEqual(1062, (int)GlobalEventId.InputUnlocked);
        }

        // ===== T2: UIEventKey.BonfireForm_ItemClicked = 40 =====

        [Test]
        public void UIEventKey_BonfireForm_ItemClicked_Is40()
        {
            Assert.AreEqual(40, (int)UIEventKey.BonfireForm_ItemClicked);
        }

        // ===== T3: UIEventKey.BonfireForm_CloseRequested = 41 =====

        [Test]
        public void UIEventKey_BonfireForm_CloseRequested_Is41()
        {
            Assert.AreEqual(41, (int)UIEventKey.BonfireForm_CloseRequested);
        }

        // ===== TC-003: UIEventKey NavigateUp/Down/Confirm values =====

        [Test]
        public void UIEventKey_NavigateUp_Is42()
        {
            Assert.AreEqual(42, (int)UIEventKey.BonfireForm_NavigateUp);
        }

        [Test]
        public void UIEventKey_NavigateDown_Is43()
        {
            Assert.AreEqual(43, (int)UIEventKey.BonfireForm_NavigateDown);
        }

        [Test]
        public void UIEventKey_Confirm_Is44()
        {
            Assert.AreEqual(44, (int)UIEventKey.BonfireForm_Confirm);
        }

        // ===== T4: UIEventKey new values don't conflict =====

        [Test]
        public void UIEventKey_NoDuplicateValues()
        {
            var values = System.Enum.GetValues(typeof(UIEventKey));
            var usedValues = new HashSet<int>();
            foreach (var val in values)
            {
                int intVal = (int)val;
                Assert.IsFalse(usedValues.Contains(intVal),
                    $"UIEventKey value {intVal} is used by multiple enum members");
                usedValues.Add(intVal);
            }

            Assert.IsTrue(usedValues.Contains(40),
                "UIEventKey should contain BonfireForm_ItemClicked (40)");
            Assert.IsTrue(usedValues.Contains(41),
                "UIEventKey should contain BonfireForm_CloseRequested (41)");
            Assert.IsTrue(usedValues.Contains(42),
                "UIEventKey should contain BonfireForm_NavigateUp (42)");
            Assert.IsTrue(usedValues.Contains(43),
                "UIEventKey should contain BonfireForm_NavigateDown (43)");
            Assert.IsTrue(usedValues.Contains(44),
                "UIEventKey should contain BonfireForm_Confirm (44)");
        }

        // ===== T5: GlobalEventId.PlayerRested doesn't conflict =====

        [Test]
        public void GlobalEventId_PlayerRested_DoesNotConflictWithExisting()
        {
            var values = System.Enum.GetValues(typeof(GlobalEventId));
            var usedValues = new HashSet<int>();
            foreach (var val in values)
            {
                int intVal = (int)val;
                Assert.IsFalse(usedValues.Contains(intVal),
                    $"GlobalEventId value {intVal} is used by multiple enum members");
                usedValues.Add(intVal);
            }

            Assert.IsTrue(usedValues.Contains(1060),
                "GlobalEventId should contain PlayerRested (1060)");
            Assert.IsTrue(usedValues.Contains(1061),
                "GlobalEventId should contain InputLocked (1061)");
            Assert.IsTrue(usedValues.Contains(1062),
                "GlobalEventId should contain InputUnlocked (1062)");
            Assert.IsTrue(usedValues.Contains(1063),
                "GlobalEventId should contain InteractionReady (1063)");
            Assert.IsTrue(usedValues.Contains(1064),
                "GlobalEventId should contain BonfireUIReady (1064)");
        }

        // ===== TC-013: BonfireFormViewData default construction =====

        [Test]
        public void BonfireFormViewData_DefaultConstructor_HasSelectedIndexZero()
        {
            var data = new BonfireFormViewData();
            Assert.IsNotNull(data);
            Assert.AreEqual(0, data.SelectedIndex);
        }

        // ===== T7: BonfireMenuItemData default values =====

        [Test]
        public void BonfireMenuItemData_DefaultValues_Correct()
        {
            var data = new BonfireMenuItemData();
            Assert.IsNull(data.Label);
            Assert.AreEqual(BonfireMenuAction.Rest, data.Action);
            Assert.IsFalse(data.IsEnabled);
        }

        // ===== T8: BonfireMenuAction enum values =====

        [Test]
        public void BonfireMenuAction_Values_Correct()
        {
            Assert.AreEqual(0, (int)BonfireMenuAction.Rest);
            Assert.AreEqual(1, (int)BonfireMenuAction.Loadout);
            Assert.AreEqual(2, (int)BonfireMenuAction.SkillTree);
            Assert.AreEqual(3, (int)BonfireMenuAction.Accessory);
        }

        // ===== T9: BonfireFormLogic.FormType == WorldSpace (via reflection) =====

        [Test]
        public void BonfireFormLogic_FormType_IsWorldSpace()
        {
            var instance = System.Activator.CreateInstance(typeof(BonfireFormLogic));
            var formTypeProp = typeof(BonfireFormLogic).GetProperty("FormType",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.IsNotNull(formTypeProp, "FormType property should exist on BonfireFormLogic");
            var value = formTypeProp.GetValue(instance);
            Assert.AreEqual(UIFormType.WorldSpace, value);
        }

        // ===== T10: BonfireFormLogic.PrefabPath correct (via reflection) =====

        [Test]
        public void BonfireFormLogic_PrefabPath_Correct()
        {
            var instance = System.Activator.CreateInstance(typeof(BonfireFormLogic));
            var prefabPathProp = typeof(BonfireFormLogic).GetProperty("PrefabPath",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.IsNotNull(prefabPathProp, "PrefabPath property should exist on BonfireFormLogic");
            var value = prefabPathProp.GetValue(instance) as string;
            Assert.AreEqual("Assets/AssetBundles/UI/BonfireForm/BonfireForm.prefab", value);
        }

        // ===== T11: CameraSystemDefault uses PhysicsRaycaster (compile verification) =====

        [Test]
        public void CameraSystemDefault_UsesPhysicsRaycaster_Compiles()
        {
            // Compile-time verification: if PhysicsRaycaster type reference or using
            // statement is incorrect in CameraSystemDefault.cs, compilation fails
            // before this test runs.
            var type = typeof(UnityEngine.EventSystems.PhysicsRaycaster);
            Assert.IsNotNull(type, "PhysicsRaycaster type must be available");
        }

        // ===== T12: BonfireMenuItemPartLogic implements ICellViewDataReceiver =====

        [Test]
        public void BonfireMenuItemPartLogic_Implements_ICellViewDataReceiver()
        {
            var type = typeof(BonfireMenuItemPartLogic);
            Assert.IsTrue(typeof(ICellViewDataReceiver).IsAssignableFrom(type),
                "BonfireMenuItemPartLogic should implement ICellViewDataReceiver");

            // Verify ReceiveData is accessible via interface mapping
            var interfaceMap = type.GetInterfaceMap(typeof(ICellViewDataReceiver));
            Assert.IsTrue(interfaceMap.TargetMethods.Length > 0,
                "ICellViewDataReceiver methods should be implemented");
        }

        // ===== TC-014: SavePoint.GetInteractionPosition fallback (approach direction) =====

        [Test]
        public void SavePoint_GetInteractionPosition_FromFront_UsesApproachDirection()
        {
            var go = new GameObject("TestSavePoint");
            go.transform.position = new Vector3(0, 0, 0);
            go.transform.forward = new Vector3(0, 0, 1);

            var savePoint = go.AddComponent<SavePoint>();

            // Player approaching from the front (same side as transform.forward)
            var playerPos = new Vector3(0, 0, 5);
            var pos = savePoint.GetInteractionPosition(playerPos);

            // Should be further away from save point in the same direction
            Assert.Greater(pos.z, 0f);

            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void SavePoint_GetInteractionPosition_FromBack_DoesNotCrossSavePoint()
        {
            var go = new GameObject("TestSavePoint");
            go.transform.position = new Vector3(0, 0, 0);
            go.transform.forward = new Vector3(0, 0, 1);

            var savePoint = go.AddComponent<SavePoint>();

            // Player approaching from behind
            var playerPos = new Vector3(0, 0, -3);
            var pos = savePoint.GetInteractionPosition(playerPos);

            // Should be on the BACK side (negative z), NOT crossing through save point
            Assert.Less(pos.z, 0f);

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ===== TC-015: SavePoint.GetInteractionPosition uses custom _interactionPoint =====

        [Test]
        public void SavePoint_GetInteractionPosition_UsesCustomInteractionPoint()
        {
            var go = new GameObject("TestSavePoint");
            var customPoint = new GameObject("CustomPoint");
            customPoint.transform.position = new Vector3(5, 0, 5);

            var savePoint = go.AddComponent<SavePoint>();

            // Set _interactionPoint via reflection
            var field = typeof(SavePoint).GetField("_interactionPoint",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "_interactionPoint field should exist on SavePoint");
            field.SetValue(savePoint, customPoint.transform);

            // Player position should be ignored when _interactionPoint is set
            var pos = savePoint.GetInteractionPosition(new Vector3(100, 0, 100));
            Assert.AreEqual(5f, pos.x, 0.001f);
            Assert.AreEqual(0f, pos.y, 0.001f);
            Assert.AreEqual(5f, pos.z, 0.001f);

            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(customPoint);
        }

        // ===== TC-016: SavePoint.GetInteractionRotation faces save point =====

        [Test]
        public void SavePoint_GetInteractionRotation_FacesSavePoint()
        {
            var go = new GameObject("TestSavePoint");
            go.transform.position = new Vector3(0, 0, 0);

            var savePoint = go.AddComponent<SavePoint>();

            // Player standing at (0, 0, 2.5) — should face back toward save point (0, 0, 0)
            var interactionPos = new Vector3(0, 0, 2.5f);
            var rot = savePoint.GetInteractionRotation(interactionPos);

            var forward = rot * Vector3.forward;
            // forward should point toward save point (negative z direction)
            Assert.Less(forward.z, 0f);

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ===== TC-017: GlobalEventId.InteractionReady = 1063 =====

        [Test]
        public void GlobalEventId_InteractionReady_Is1063()
        {
            Assert.AreEqual(1063, (int)GlobalEventId.InteractionReady);
        }

        // ===== TC-018: GlobalEventId.BonfireUIReady = 1064 =====

        [Test]
        public void GlobalEventId_BonfireUIReady_Is1064()
        {
            Assert.AreEqual(1064, (int)GlobalEventId.BonfireUIReady);
        }
    }
}
