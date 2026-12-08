using Hadal.Player;
using Hadal.UI;
using HadalSalvage.Core;
using HadalSalvage.Enemies;
using HadalSalvage.Generation;
using HadalSalvage.Inventory;
using UnityEngine;

namespace HadalSalvage.Economy
{
    /// <summary>
    /// Thin demo bootstrap attached to PlayerRig: wires PlayerVitalsRunner, PlayerInventoryLoadout,
    /// GridInventoryUiAdapter, SonarProvider, LootContainerInteractable UI opening, and PlayerContext.
    /// </summary>
    public sealed class DemoPlayerBootstrap : MonoBehaviour
    {
        [SerializeField] private StationFloorGenerator floorGenerator;
        [SerializeField, Min(1f)] private float maxCarryWeightKg = 24f;
        [SerializeField, Range(0.1f, 1f)] private float minWeightSpeedMultiplier = 0.4f;

        private UnderwaterPlayerController _controller;
        private Rigidbody _body;
        private Camera _mainCamera;
        private PlayerVitalsRunner _vitals;
        private IPlayerLightState _lightState;
        private InventoryScreenUI _inventoryScreen;
        private PlayerInventoryLoadout _loadout;
        private GridInventoryUiAdapter _backpackAdapter;
        private GridInventoryUiAdapter _activeCrateAdapter;
        private PlayerContext _context;
        private bool _positionedForCurrentFloor;

        public PlayerContext Context => EnsureInitialized();
        public PlayerInventoryLoadout Loadout => _loadout;
        public PlayerVitalsRunner Vitals => _vitals;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            LootContainerInteractable.OnLootPanelRequested += HandleLootPanelRequested;
            if (floorGenerator == null)
            {
                floorGenerator = FindFirstObjectByType<StationFloorGenerator>();
            }

            if (floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated += HandleFloorGenerated;
            }
        }

        private void Start()
        {
            EnsureInitialized();
            if (_inventoryScreen != null && _backpackAdapter != null)
            {
                _inventoryScreen.SetPlayerInventory(_backpackAdapter);
            }

            if (!_positionedForCurrentFloor && floorGenerator != null && floorGenerator.CurrentFloor != null)
            {
                HandleFloorGenerated(floorGenerator.CurrentFloor);
            }
        }

        private void OnDisable()
        {
            LootContainerInteractable.OnLootPanelRequested -= HandleLootPanelRequested;
            if (floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated -= HandleFloorGenerated;
            }
        }

        private void OnDestroy()
        {
            DisposeCrateAdapter();
            _backpackAdapter?.Dispose();
            _loadout?.Dispose();
        }

        private void Update()
        {
            if (_vitals == null || _loadout == null)
            {
                return;
            }

            float weight = _loadout.TotalWeightKg;
            bool sprinting = _controller != null && _controller.IsSprinting;
            bool swimming = _controller != null && _controller.Mode == LocomotionMode.Swim;
            _vitals.SetExertionState(weight, sprinting, swimming);
            if (_context != null)
            {
                _context.CarryWeightKg = weight;
            }
        }

        public void SetFloorGenerator(StationFloorGenerator generator)
        {
            if (floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated -= HandleFloorGenerated;
            }

            floorGenerator = generator;
            if (isActiveAndEnabled && floorGenerator != null)
            {
                floorGenerator.OnFloorGenerated += HandleFloorGenerated;
            }
        }

        public PlayerContext EnsureInitialized()
        {
            if (_context != null)
            {
                return _context;
            }

            _controller = GetComponentInChildren<UnderwaterPlayerController>(true);
            _body = _controller != null ? _controller.GetComponent<Rigidbody>() : GetComponentInChildren<Rigidbody>(true);
            _mainCamera = GetComponentInChildren<Camera>(true);
            _lightState = GetComponentInChildren<IPlayerLightState>(true);
            _inventoryScreen = GetComponentInChildren<InventoryScreenUI>(true);

            GameObject playerObj = _body != null ? _body.gameObject : gameObject;
            _vitals = playerObj.GetComponent<PlayerVitalsRunner>();
            if (_vitals == null)
            {
                _vitals = playerObj.AddComponent<PlayerVitalsRunner>();
            }

            if (GetComponentInChildren<SonarProvider>(true) == null)
            {
                gameObject.AddComponent<SonarProvider>();
            }

            _loadout = new PlayerInventoryLoadout();
            _backpackAdapter = new GridInventoryUiAdapter(_loadout, maxCarryWeightKg, minWeightSpeedMultiplier, publishMovementSpeed: true);

            _context = new PlayerContext(
                playerObject: playerObj,
                playerTransform: playerObj.transform,
                cameraTransform: _mainCamera != null ? _mainCamera.transform : null,
                damageable: _vitals,
                lightState: _lightState,
                hasCutter: true,
                carryWeightKg: 0f);

            return _context;
        }

        private void HandleFloorGenerated(GeneratedFloorContext floor)
        {
            if (floor == null || floor.StartRoom == null)
            {
                return;
            }

            _positionedForCurrentFloor = true;
            if (_vitals != null && floor.BiomeConfig != null)
            {
                _vitals.SetSectorPressureMultiplier(floor.BiomeConfig.PressureOxygenMultiplier);
            }

            Vector3 spawnPos = floor.StartRoom.transform.position + Vector3.up * 0.1f;
            if (_body != null)
            {
                _body.linearVelocity = Vector3.zero;
                _body.position = spawnPos;
                _body.transform.position = spawnPos;
            }
            else
            {
                transform.position = spawnPos;
            }
        }

        private void HandleLootPanelRequested(PlayerContext ctx, GridInventoryModel crateGrid)
        {
            if (crateGrid == null)
            {
                return;
            }

            if (_inventoryScreen == null)
            {
                _inventoryScreen = GetComponentInChildren<InventoryScreenUI>(true);
            }

            if (_inventoryScreen == null)
            {
                return;
            }

            DisposeCrateAdapter();
            _activeCrateAdapter = new GridInventoryUiAdapter(crateGrid, publishMovementSpeed: false);
            _inventoryScreen.OpenContainer(_activeCrateAdapter, "КОНТЕЙНЕР С ЛУТОМ");
        }

        private void DisposeCrateAdapter()
        {
            if (_activeCrateAdapter != null)
            {
                _activeCrateAdapter.Dispose();
                _activeCrateAdapter = null;
            }
        }
    }
}
