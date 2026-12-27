using System.Collections.Generic;
using DG.Tweening;
using GenBall.Event;
using GenBall.GameCamera;
using GenBall.Map;
using GenBall.Player;
using GenBall.Procedure.Game;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Main;
using Yueyn.Resource;
using Yueyn.UI;
using Yueyn.Utils;

namespace GenBall.UI
{
    public class BonfireFormLogic : BusinessFormLogic
    {
        // ### GENERATED_BINDINGS_START ###
        public override string PrefabPath =>
            "Assets/AssetBundles/UI/BonfireForm/BonfireForm.prefab";
        public override UIFormType FormType => UIFormType.WorldSpace;
        public BonfireFormView View { get; private set; }
        // ### GENERATED_BINDINGS_END ###

        private const string CellPrefabPath = "Assets/AssetBundles/UI/BonfireForm/BonfireMenuItem.prefab";

        private SavePoint _savePoint;
        private PartLogicCellViewListLogic _listPartLogic;
        // Default scale is intentionally tiny (~1m world height if PositionCanvasInFrontOfCamera fails).
        // PositionCanvasInFrontOfCamera overwrites this with the correct viewport-fill value.
        private float _targetCanvasScale = 0.001f;

        public static BonfireFormLogic Open(SavePoint savePoint)
        {
            return BusinessLogicManager.Instance.CreateLogic<BonfireFormLogic>(logic =>
            {
                logic._savePoint = savePoint;
            });
        }

        protected override void OnFormCreated()
        {
            base.OnFormCreated();
            View = BoundForm.GetComponentInChildren<BonfireFormView>();

            // Create menu list Part dynamically (may fail if prefab bindings not generated)
            if (View != null && View.MenuListContainer != null)
            {
                _listPartLogic = BusinessLogicManager.Instance.CreateLogic<PartLogicCellViewListLogic>(
                    p => p.ParentTransform = View.MenuListContainer);
                AddPartLogic(_listPartLogic);

                // Build menu items (needs _listPartLogic)
                BuildMenuItems();
            }
            else
            {
                Debug.LogWarning("[BonfireForm] View or MenuListContainer is null — menu will not be built. " +
                    "Run UiViewBinding code generation on the BonfireForm prefab.");
            }

            // Position canvas relative to save point (needs View)
            if (View != null)
                PositionCanvasInFrontOfCamera(BoundForm);

            // Apply scale (non-zero so CanvasRenderer generates mesh; viewport-fill value
            // calculated by PositionCanvasInFrontOfCamera above).
            // Animate alpha only — we use a static scale for the hologram projection feel.
            BoundForm.transform.localScale = new Vector3(_targetCanvasScale, _targetCanvasScale, 1f);
            if (View != null && View.CanvasGroup != null)
            {
                View.CanvasGroup.alpha = 0f;
                View.CanvasGroup.DOFade(1f, 0.3f)
                    .SetEase(Ease.OutBack)
                    .OnComplete(() => CEventRouter.Instance.FireNow((int)GlobalEventId.BonfireUIReady));
            }
            else
            {
                CEventRouter.Instance.FireNow((int)GlobalEventId.BonfireUIReady);
            }
        }

        protected override void OnFormBound(UIFormScript form)
        {
            base.OnFormBound(form);

            // Set worldCamera for WorldSpace Canvas
            var camSystem = SystemRepository.Instance.GetSystem<ICameraSystem>();
            if (camSystem?.MainCamera != null)
                form.Canvas.worldCamera = camSystem.MainCamera;

            // Subscribe to UI events
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe<BonfireMenuAction>(
                (int)UIEventKey.BonfireForm_ItemClicked, OnItemClicked);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe(
                (int)UIEventKey.BonfireForm_CloseRequested, OnCloseRequested);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe(
                (int)UIEventKey.BonfireForm_NavigateUp, OnNavigateUp);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe(
                (int)UIEventKey.BonfireForm_NavigateDown, OnNavigateDown);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe(
                (int)UIEventKey.BonfireForm_Confirm, OnConfirm);
        }

        protected override void OnFormUnbound(UIFormScript form)
        {
            // Fire input unlocked so PlayerDecisionLayer resumes
            CEventRouter.Instance.FireNow((int)GlobalEventId.InputUnlocked);

            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe<BonfireMenuAction>(
                (int)UIEventKey.BonfireForm_ItemClicked, OnItemClicked);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_CloseRequested, OnCloseRequested);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_NavigateUp, OnNavigateUp);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_NavigateDown, OnNavigateDown);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_Confirm, OnConfirm);

            if (_listPartLogic != null)
            {
                RemovePartLogic(_listPartLogic);
                _listPartLogic = null;
            }

            View = null;
            base.OnFormUnbound(form);
        }

        protected override void OnFormDestroying()
        {
            // Belt-and-suspenders: ensure input is unlocked
            CEventRouter.Instance.FireNow((int)GlobalEventId.InputUnlocked);

            // Belt-and-suspenders unsubscribe
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe<BonfireMenuAction>(
                (int)UIEventKey.BonfireForm_ItemClicked, OnItemClicked);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_CloseRequested, OnCloseRequested);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_NavigateUp, OnNavigateUp);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_NavigateDown, OnNavigateDown);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe(
                (int)UIEventKey.BonfireForm_Confirm, OnConfirm);

            base.OnFormDestroying();
        }

        private void BuildMenuItems()
        {
            var cellPrefab = CResourceManager.Instance.LoadSync<GameObject>(CellPrefabPath);
            if (cellPrefab == null)
            {
                Debug.LogError($"[BonfireForm] Failed to load cell prefab: {CellPrefabPath}");
                return;
            }

            var items = new List<object>
            {
                new BonfireMenuItemData { Label = "休 息", Action = BonfireMenuAction.Rest, IsEnabled = true },
                new BonfireMenuItemData { Label = "配 装", Action = BonfireMenuAction.Loadout, IsEnabled = false },
                new BonfireMenuItemData { Label = "技能树", Action = BonfireMenuAction.SkillTree, IsEnabled = false },
                new BonfireMenuItemData { Label = "配 件", Action = BonfireMenuAction.Accessory, IsEnabled = false },
            };

            _listPartLogic.SetItems(items, cellPrefab);
        }

        private void OnItemClicked(BonfireMenuAction action)
        {
            if (action == BonfireMenuAction.Rest)
            {
                OnRestClicked();
            }
            // Other actions: currently disabled buttons, should not fire
        }

        private async void OnRestClicked()
        {
            var gameManager = SystemRepository.Instance.GetSystem<IGameManagerSystem>();
            if (gameManager != null)
            {
                var result = await gameManager.SaveGame();
                if (!result)
                    Debug.LogWarning("[BonfireForm] SaveGame failed during rest.");
            }

            // Fire PlayerRested event (hook for D-3g combat state reset)
            CEventRouter.Instance.FireNow((int)GlobalEventId.PlayerRested);

            CloseForm();
        }

        private void OnCloseRequested()
        {
            // Play collapse animation then close
            var form = BoundForm;
            if (form != null)
            {
                var canvasGroup = View?.CanvasGroup;
                if (canvasGroup != null)
                    canvasGroup.DOFade(0f, 0.2f).SetEase(Ease.InBack);

                form.transform.DOScale(0f, 0.2f)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => CloseForm());
            }
            else
            {
                CloseForm();
            }
        }

        private void OnNavigateUp()
        {
            if (View == null) return;
            var data = View.ViewData;

            int itemCount = 4; // Hardcoded to match BuildMenuItems
            data.SelectedIndex = (data.SelectedIndex - 1 + itemCount) % itemCount;
            View.SetViewData(data);
        }

        private void OnNavigateDown()
        {
            if (View == null) return;
            var data = View.ViewData;

            int itemCount = 4; // Hardcoded to match BuildMenuItems
            data.SelectedIndex = (data.SelectedIndex + 1) % itemCount;
            View.SetViewData(data);
        }

        private void OnConfirm()
        {
            // Fire ItemClicked with the action for the currently selected menu item
            if (View == null) return;
            var data = View.ViewData;

            BonfireMenuAction action;
            switch (data.SelectedIndex)
            {
                case 0: action = BonfireMenuAction.Rest; break;
                case 1: action = BonfireMenuAction.Loadout; break;
                case 2: action = BonfireMenuAction.SkillTree; break;
                case 3: action = BonfireMenuAction.Accessory; break;
                default: return;
            }

            Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                (int)UIEventKey.BonfireForm_ItemClicked, action);
        }

        private void PositionCanvasInFrontOfCamera(UIFormScript form)
        {
            var camSystem = SystemRepository.Instance.GetSystem<ICameraSystem>();
            var cam = camSystem?.MainCamera;
            if (cam == null || _savePoint == null) return;

            var playerSystem = SystemRepository.Instance.GetSystem<IPlayerSystem>();
            var playerPos = playerSystem?.Player != null
                ? playerSystem.Player.transform.position
                : cam.transform.position;

            var savePointPos = _savePoint.transform.position;

            // Projection direction: save point → player (horizontal only)
            Vector3 toPlayer = playerPos - savePointPos;
            Vector3 horizontalDir = new Vector3(toPlayer.x, 0f, toPlayer.z).normalized;
            if (horizontalDir == Vector3.zero)
                horizontalDir = _savePoint.transform.forward;

            // Canvas at save point + offset (hologram projected from device)
            var canvasPos = savePointPos
                + horizontalDir * View.CanvasOffsetHorizontal
                + Vector3.up * View.CanvasOffsetVertical;

            // Canvas faces player with configurable tilt for "projection feel"
            var baseRot = Quaternion.LookRotation(playerPos - canvasPos);
            var tilt = Quaternion.Euler(View.CanvasTiltPitch, View.CanvasTiltYaw, 0f);
            var canvasRot = baseRot * tilt;

            var canvasTransform = form.transform;
            canvasTransform.position = canvasPos;
            canvasTransform.rotation = canvasRot;

            // Calculate target world-size to fill _canvasFillRatio of viewport at this distance
            float distanceToCamera = Vector3.Distance(canvasPos, cam.transform.position);
            float fovRad = cam.fieldOfView * Mathf.Deg2Rad;
            float visibleHeight = 2f * distanceToCamera * Mathf.Tan(fovRad * 0.5f);
            float targetWorldHeight = visibleHeight * View.CanvasFillRatio;
            float targetWorldWidth = targetWorldHeight * cam.aspect;

            // Canvas WorldSpace size formula:
            //   WorldSize = (sizeDelta / referencePixelsPerUnit) * localScale
            // We want internal resolution ~1920×1080, so sizeDelta≈1920×1080.
            // With referencePixelsPerUnit=1 → 1 px = 1 world unit → WorldSize = sizeDelta * localScale.
            // With default referencePixelsPerUnit=100 → 1 px = 0.01 world unit.
            //
            // Set referencePixelsPerUnit=1 so the math is 1:1 and we get crisp rendering
            // at the designed resolution (1920×1080 internal).
            form.Canvas.referencePixelsPerUnit = 1f;

            float designPixelsW = 1920f;
            float designPixelsH = 1080f;
            var designSizeDelta = new Vector2(designPixelsW, designPixelsH); // (1920, 1080)

            var rectTransform = form.GetComponent<RectTransform>();
            if (rectTransform != null)
                rectTransform.sizeDelta = designSizeDelta;

            // referencePixelsPerUnit=1 → WorldSize = sizeDelta * localScale
            // targetWorldHeight = designSizeDelta.y * _targetCanvasScale
            _targetCanvasScale = targetWorldHeight / designSizeDelta.y;

            Debug.Log($"[BonfireForm] SavePoint=({savePointPos.x:F2},{savePointPos.y:F2},{savePointPos.z:F2})");
            Debug.Log($"[BonfireForm] Player=({playerPos.x:F2},{playerPos.y:F2},{playerPos.z:F2})");
            Debug.Log($"[BonfireForm] Cam=({cam.transform.position.x:F2},{cam.transform.position.y:F2},{cam.transform.position.z:F2}) FOV={cam.fieldOfView}");
            Debug.Log($"[BonfireForm] Canvas pos=({canvasPos.x:F2},{canvasPos.y:F2},{canvasPos.z:F2}) distToCam={distanceToCamera:F2}");
            Debug.Log($"[BonfireForm] worldSize=({targetWorldWidth:F2},{targetWorldHeight:F2}) scale={_targetCanvasScale:F4} fillRatio={View.CanvasFillRatio} offsetH={View.CanvasOffsetHorizontal} tilt=({View.CanvasTiltPitch},{View.CanvasTiltYaw})");
        }
    }
}
