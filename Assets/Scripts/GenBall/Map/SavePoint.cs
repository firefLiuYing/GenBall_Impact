using System.Collections.Generic;
using GenBall.CombatState;
using GenBall.Event;
using GenBall.Interact;
using GenBall.Player;
using GenBall.UI;
using GenBall.Procedure;
using GenBall.Procedure.Game;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.Map
{
    public class SavePoint : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private List<EventAdapter> _interactEvents = new();

        [SerializeField]
        private string _displayName;

        [SerializeField]
        private Transform _interactionPoint;

        private ICombatStateSystem _combatStateSystem;
        private ISceneStateSystem _sceneStateSystem;
        private IGameManagerSystem _gameManager;
        private bool _isInteracting;

        [SerializeField]
        private float _interactionDistance = 2.5f;

        /// <summary>Set by SpawnBonfires during scene initialization.</summary>
        public int SavePointIndex { get; private set; } = -1;

        /// <summary>
        /// Whether this save point has been unlocked.
        /// Set by SpawnBonfires (from save data) or Interact() (first-time unlock).
        /// </summary>
        public bool IsUnlocked { get; private set; }

        /// <summary>
        /// Compute the interaction position based on the player's approach direction.
        /// If _interactionPoint is explicitly set, use it directly.
        /// Otherwise, calculate from the save point outward in the direction the player is approaching from.
        /// </summary>
        public Vector3 GetInteractionPosition(Vector3 playerPosition)
        {
            if (_interactionPoint != null)
                return _interactionPoint.position;

            var toPlayer = (playerPosition - transform.position).normalized;
            return transform.position + toPlayer * _interactionDistance;
        }

        /// <summary>
        /// The rotation the player should face when interacting — always face the save point.
        /// </summary>
        public Quaternion GetInteractionRotation(Vector3 interactionPosition)
        {
            if (_interactionPoint != null)
                return _interactionPoint.rotation;

            return Quaternion.LookRotation(transform.position - interactionPosition);
        }

        /// <summary>
        /// Injected by SpawnBonfires during scene initialization.
        /// </summary>
        public void SetConfig(string displayName, int index, bool isUnlocked)
        {
            _displayName = displayName;
            SavePointIndex = index;
            IsUnlocked = isUnlocked;
            ApplyVisualState();
        }

        private void Awake()
        {
            _combatStateSystem = SystemRepository.Instance.GetSystem<ICombatStateSystem>();
            _sceneStateSystem = SystemRepository.Instance.GetSystem<ISceneStateSystem>();
            _gameManager = SystemRepository.Instance.GetSystem<IGameManagerSystem>();
        }

        private void OnEnable()
        {
            CEventRouter.Instance.Subscribe((int)GlobalEventId.InputUnlocked, OnInteractionEnded);
        }

        private void OnDisable()
        {
            CEventRouter.Instance.Unsubscribe((int)GlobalEventId.InputUnlocked, OnInteractionEnded);
        }

        private void OnInteractionEnded()
        {
            _isInteracting = false;
        }

        public string OperationDescription => _displayName;
        public bool CanInteract => _combatStateSystem != null && !_combatStateSystem.IsInCombat && !_isInteracting;

        public void Interact()
        {
            if (!CanInteract) return;
            var player = SystemRepository.Instance.GetSystem<IPlayerSystem>()?.Player;
            if (!player || player.GetComponent<WeaponTrial>()?.WaveActive == true ||
                !player.TryGetComponent<FieldMenu>(out var menu) || menu.IsOpen) return;
            if (!IsUnlocked) Unlock();
            _isInteracting = menu.OpenStation(SavePointIndex, _displayName);
        }

        private void Unlock()
        {
            IsUnlocked = true;
            ApplyVisualState();

            // Register in memory
            var sceneName = gameObject.scene.name;
            _sceneStateSystem?.UnlockSavePoint(sceneName, SavePointIndex);

            // Persist incrementally
            PersistUnlockState(sceneName);

            // Fire configured events (e.g., effects, sounds)
            foreach (var evt in _interactEvents)
            {
                evt?.Fire();
            }

            Debug.Log($"[SavePoint] Unlocked: {_displayName} (index={SavePointIndex})");
        }

        private async void PersistUnlockState(string sceneName)
        {
            if (_gameManager == null) return;

            var mapProvider = _gameManager.GetProvider("Map") as MapSaveDataProvider;
            if (mapProvider == null) return;

            // Ensure the scene entry exists in provider's runtime data
            var sceneData = mapProvider.RuntimeData.unlockedScenes
                .Find(s => s.sceneName == sceneName);
            if (sceneData == null)
            {
                sceneData = new SceneSaveData
                {
                    sceneName = sceneName,
                    unlockedSavePoints = new List<int>(),
                    killedEnemyUnits = new List<int>(),
                };
                mapProvider.RuntimeData.unlockedScenes.Add(sceneData);
            }

            if (!sceneData.unlockedSavePoints.Contains(SavePointIndex))
                sceneData.unlockedSavePoints.Add(SavePointIndex);

            // Collect updated state and persist
            if (_gameManager.CurSaveIndex < 0 || (_gameManager.Mode & RunningMode.SaveData) == 0) return;
            var json = JsonUtility.ToJson(new SceneSaveDataListWrapper { scenes = mapProvider.RuntimeData.unlockedScenes });
            var fields = new Dictionary<string, string>
            {
                { SaveFieldKeys.Map.UnlockedScenes, json }
            };
            await _gameManager.UpdateSaveFields("Map", fields);
        }

        private void ApplyVisualState()
        {
            // TODO: swap materials/animations for locked vs unlocked
            // Placeholder implementation — subclasses or future VFX integration
        }

        public void OnFocused()
        {
            Debug.Log($"[SavePoint] Focused: {_displayName}");
        }

        public void OnUnfocused()
        {
            Debug.Log($"[SavePoint] Unfocused: {_displayName}");
        }
    }
}
