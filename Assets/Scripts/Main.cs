using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Main : MonoBehaviour
{
    //Game state
    private const ushort MAX_UNITS = ushort.MaxValue;
    private const float INITIAL_TIME_BETWEEN_NEW_SHIP_SPAWNS = 5f;
    private const byte DECREASE_SPAWN_TIME_EVERY_X_SHIPS = 5;
    private const float DECREASE_SPAWN_TIME_VALUE = .25f;
    private const float SHIP_SPAWN_DISTANCE = 20f;
    private const float SHIP_MAX_DISTANCE_FROM_TOWER = 15f;
    private const float SHIP_MIN_DISTANCE_FROM_TOWER = 14f;
    private const float MIN_SPAWN_TIME_VALUE = 1f;
    private const byte SHIP_HEALTH_INCREMENT = 30;
    private const byte INCEREASE_CANNON_COUNT_EVERY_X_SHIP_SPAWNS = 20;
    private const byte MAX_CANNONS_COUNT_ON_A_SINGLE_SHIP = 4;
    private const ushort ZERO_INDEX_USED_AS_INVALID = 0;
    private const float RAYCAST_MAX_DISTANCE = 1000f;
    private const float TIME_SCALE_DEFAULT = 1f;
    private const float TIME_SCALE_SLOWMO = 0.1f;
    private const ushort PLAYER_BASE_HEAL_VALUE = 1;

    //UI
    private const ushort UI_MAX_HEALTHBAR_COUNT = 100;
    private const float UI_HORIZONTAL_PADDING = 40f;
    private const float UI_VERTICAL_PADDING = 40f;
    private const float UI_SPACE_BETWEEN_ELEMENTS = 20f;
    private const float UI_HEALTHBAR_VERTICAL_OFFSET = 5f;
    private const int UI_GAME_OVER_SCREEN_FONT_SIZE = 64;

    //INPUT
    private const string INPUT_MOUSE_INTERACTION_ACTION_NAME = "MouseInteraction";
    private const string INPUT_RESTART_LEVEL_ACTION_NAME = "Restart";

    [Header("Gameplay")]
    [SerializeField] private GameObject cannonPrefab = null;
    [SerializeField] private GameObject cannonballPrefab = null;
    [SerializeField] private GameObject shipPrefab = null;
    [SerializeField] private LayerMask clickableLayerMask = 0;

    [Header("UI")]
    [SerializeField] private Canvas canvas = null;
    [SerializeField] private Button buttonPrefab = null;
    [SerializeField] private TextMeshProUGUI labelPrefab = null;
    [SerializeField] private Image healthbarPrefab = null;
    [SerializeField] private Color colorButtonBackground = Color.white;
    [SerializeField] private CanvasGroup tutorialScreenCanvasGroup = null;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSourceSFX = null;
    [SerializeField] private AudioClip audioStoneImpact = null;
    [SerializeField] private AudioClip audioWoodImpact = null;
    [SerializeField] private AudioClip audioCannonShoot = null;

    public enum UnitType
    {
        None,
        Tower,
        Ship,
        Cannon,
        ClickableResource,
        Projectile,
    }

    [Serializable]
    public struct Unit
    {
        //Core
        public UnitType type;
        public bool isEnemy;
        [HideInInspector] public ushort ownerIdx;
        [HideInInspector] public ushort targetIdx;
        public float movementSpeed;
        public float rotationSpeed;
        //Life/death
        public bool isDead;
        public ushort maxHealth;
        [HideInInspector] public ushort health;
        public float maxLifetime;
        [HideInInspector] public float currentLifetime;
        public float deathAnimTime;
        [HideInInspector] public float deathTimer;
        public float deathSinkDistance;
        public ushort goldEarnedOnKill;
        //ATtacking
        public ushort damage;
        public float rateOfAttacks; // In attacks per second
        [HideInInspector] public float attackTimer;
        //Resources granted
        public ushort woodGrantedOnClick;
        public ushort goldGrantedOnClick;
        public ushort stoneGrantedOnClick;
        public ushort metalGrantedOnClick;
    }

    private Unit STANDARD_CANNON = new Unit()
    {
        type = UnitType.Cannon,
        rateOfAttacks = 1f,
        damage = 1,
        rotationSpeed = 270f,
    };

    private Unit ENEMY_SHIP = new Unit()
    {
        type = UnitType.Ship,
        maxHealth = 20,
        movementSpeed = 4f,
        rotationSpeed = 90f,
        deathAnimTime = 2f,
        deathSinkDistance = 15f,
        goldEarnedOnKill = 2,
        isEnemy = true
    };

    private Unit CANNONBALL = new Unit()
    {
        type = UnitType.Projectile,
        maxLifetime = 1f,
        movementSpeed = 50f,
    };

    private enum PlayerResourceType
    {
        GOLD, WOOD, STONE, METAL
    }

    // Using TMP Sprites for this
    private Dictionary<PlayerResourceType, string> ICON_STRINGS_RESOURCES = new(){
        {PlayerResourceType.GOLD, "<sprite=2>"},
        {PlayerResourceType.WOOD, "<sprite=1>"},
        {PlayerResourceType.STONE, "<sprite=0>"},
        {PlayerResourceType.METAL, "<sprite=3>"}
    };
    private const string ICON_STRING_HEALTH = "<sprite=4>";

    private struct UnitHealthbar
    {
        public Image healthBarBackground;
        public Image healthbarForeground;
        public ushort unitIdx;
    }

    private struct StatusChangeDissapearingText
    {
        public float startScale;
        public float endScale;
        public float animationDuration;
        [HideInInspector] public float animationTimer;
        public Color startColor;
        public Color endColor;
        public Vector3 movementDirection;
        public float movementSpeed;
        public TextMeshProUGUI textObject;
    }

    private struct PlayerAction
    {
        public enum PlayerActionType
        {
            Upgrade,
            BuyUnit
        }

        public enum UpgradeType
        {
            HealValue,
            BonusDamage,
            AttackRate
        };

        public PlayerActionType type;

        public UpgradeType upgradeType;
        public UnitType unitType;

        public float currentBonus;
        public float bonusPerUpgrade;
        //Want these to align neatly in memory so keeping it as seperate values.
        //Will be changed if number of resource types raise.
        public ushort costInGold;
        public ushort costInWood;
        public ushort costInMetal;
        public ushort costInStone;

        public TextMeshProUGUI objectTextNameLabel;
        public TextMeshProUGUI objectTextUseCost;

        public string nameLabel;
        public string iconPath;

        public bool hasInputToConsume;
    }

    private PlayerAction[] playerActions =
    {
        new PlayerAction()
        {
            type = PlayerAction.PlayerActionType.Upgrade,
            upgradeType = PlayerAction.UpgradeType.BonusDamage,
            bonusPerUpgrade = 1,
            costInGold = 10,

            nameLabel = "Damage",
            iconPath = "Icons/cannon-ball",
        },
        new PlayerAction()
        {
            type = PlayerAction.PlayerActionType.Upgrade,
            upgradeType = PlayerAction.UpgradeType.HealValue,
            bonusPerUpgrade = 1,
            costInGold = 10,

            nameLabel = "Heal per Click",
            iconPath = "Icons/castle-door",
        },
        new PlayerAction()
        {
            type = PlayerAction.PlayerActionType.Upgrade,
            upgradeType = PlayerAction.UpgradeType.AttackRate,
            bonusPerUpgrade = 0.25f,
            costInGold = 10,

            nameLabel = "Attack Rate",
            iconPath = "Icons/flag-pennant",
        },
        new PlayerAction()
        {
            type = PlayerAction.PlayerActionType.BuyUnit,
            unitType = UnitType.Cannon,
            costInMetal = 10,
            costInWood = 10,
            costInStone = 5,

            nameLabel = "Cannon",
            iconPath = "Icons/cannon-mobile",
        }
    };

    //Input
    private InputAction mouseClick = null;
    private InputAction restartGame = null;
    private bool isSpawningNewUnit = false;
    private GameObject spawnedUnitGameObject = null;

    //UI
    private TextMeshProUGUI playerResourcesLabel = null;
    private UnitHealthbar[] healthbars = new UnitHealthbar[UI_MAX_HEALTHBAR_COUNT];
    private List<byte> availableHealthbarsIndexes = new();
    private StatusChangeDissapearingText[] dissapearingTexts = new StatusChangeDissapearingText[byte.MaxValue];
    private byte dissapearingTextsNextIdx = 0;

    //Game State
    private ushort playerTowerIdx = ZERO_INDEX_USED_AS_INVALID;
    private bool isGameOver = false;
    private int enemyShipsDestroyed = 0;
    private int enemyShipsSpawned = 0;
    private float enemyShipSpawnTimer = 0f;
    private int playerGold = 100;
    private int playerWood = 30;
    private int playerStone = 30;
    private int playerMetal = 30;

    // I use 0 index as invalid value here for easier checks
    private Unit[] units = new Unit[MAX_UNITS];
    private GameObject[] unitObjects = new GameObject[MAX_UNITS];
    private ushort[] unitFreeSlotsIndexes = new ushort[MAX_UNITS];
    private ushort unitFreeSlotCount = 0;

    //Cache
    private RaycastHit raycastCache = new RaycastHit();

    private void Start()
    {
        //Initialize Free Slots
        for (ushort i = 0; i < MAX_UNITS; i++)
        {
            if (i == ZERO_INDEX_USED_AS_INVALID)
            {
                continue;
            }

            unitFreeSlotsIndexes[unitFreeSlotCount] = i;
            unitFreeSlotCount += 1;
        }

        //zero index as wrong value so we can treat idx == 0 as null
        units[ZERO_INDEX_USED_AS_INVALID] = new Unit();
        unitObjects[ZERO_INDEX_USED_AS_INVALID] = null;

        restartGame = InputSystem.actions.FindAction(INPUT_RESTART_LEVEL_ACTION_NAME);
        mouseClick = InputSystem.actions.FindAction(INPUT_MOUSE_INTERACTION_ACTION_NAME);

        //Initialize healthbars before spawning anything
        for (int i = 0; i < healthbars.Length; i++)
        {
            Image healthbarParent = Instantiate(healthbarPrefab);
            healthbarParent.transform.SetParent(canvas.transform);
            healthbarParent.transform.localScale = Vector3.one;
            healthbars[i].healthBarBackground = healthbarParent;
            healthbars[i].healthbarForeground = healthbarParent.transform.GetChild(0).GetComponent<Image>();
            healthbarParent.gameObject.SetActive(false);
            availableHealthbarsIndexes.Add((byte)i);
        }

        //Find and initialize scene objects like player tower/clickable resources etc
        ObjectData[] _uninitializedSceneObjects = (ObjectData[])Resources.FindObjectsOfTypeAll(typeof(ObjectData));

        for (int i = 0; i < _uninitializedSceneObjects.Length; i++)
        {
            AddExistingSceneUnit(_uninitializedSceneObjects[i].gameObject, _uninitializedSceneObjects[i].unitData);
            Destroy(_uninitializedSceneObjects[i]);
        }

        //Initialize UI
        var _currentX = -UI_HORIZONTAL_PADDING; //move left
        var _currentY = UI_VERTICAL_PADDING; //move up

        Vector2 _buttonSize = buttonPrefab.GetComponent<RectTransform>().sizeDelta;

        for (ushort i = 0; i < playerActions.Length; i++)
        {
            Button _button = CreateTextureButton(Resources.Load<Sprite>(playerActions[i].iconPath), colorButtonBackground, canvas);
            ushort _idx = i; //to avoid loop value binding shenanigans
            _button.onClick.AddListener(() => OnPlayerActionClicked(_idx));
            SetUIAnchorsBottomRight(_button.gameObject, new Vector2(_currentX, _currentY));

            TextMeshProUGUI _nameLabel = CreateLabel(canvas, GetLabelStringForPlayerAction(playerActions[i]));
            SetUIAnchorsBottomRight(_nameLabel.gameObject, new Vector2(_currentX - _buttonSize.x - UI_SPACE_BETWEEN_ELEMENTS, _currentY + _buttonSize.y / 2f)); //taking pivot into account
            _nameLabel.autoSizeTextContainer = true;

            playerActions[i].objectTextNameLabel = _nameLabel;
            _currentY += _buttonSize.y + UI_SPACE_BETWEEN_ELEMENTS;
        }

        playerResourcesLabel = CreateLabel(canvas, GetPlayerResourcesString());
        SetUIAnchorsTopRight(playerResourcesLabel.gameObject, new Vector2(-UI_VERTICAL_PADDING, -UI_HORIZONTAL_PADDING));
        playerResourcesLabel.autoSizeTextContainer = true;
    }

    private void Update()
    {
        if (restartGame.WasPerformedThisFrame())
        {
            Time.timeScale = TIME_SCALE_DEFAULT;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        if (isGameOver == true)
        {
            return;
        }
        
        //Slowly hide tutorial screen before first spawn
        if (tutorialScreenCanvasGroup.alpha > 0f)
        {
            tutorialScreenCanvasGroup.alpha -= Time.deltaTime / INITIAL_TIME_BETWEEN_NEW_SHIP_SPAWNS;
        }

        List<ushort> _aliveEnemyShipsIdxs = new List<ushort>();
        List<ushort> _deadEnemyShipsIdxs = new List<ushort>();
        List<ushort> _cannonsIdxs = new List<ushort>();
        List<ushort> _projectilesIdxs = new List<ushort>();
       
        //gathering loop first
        unitFreeSlotCount = 0;

        for (ushort i = 0; i < units.Length; i++)
        {
            if(i == ZERO_INDEX_USED_AS_INVALID)
            {
                continue;
            }

            //If type == None it means its empty/unused
            if (units[i].type == UnitType.None)
            {
                unitFreeSlotsIndexes[unitFreeSlotCount] = i;
                unitFreeSlotCount += 1;
                continue;
            }

            //Remove units over their max lifetime
            if (units[i].maxLifetime > 0)
            {
                units[i].currentLifetime += Time.deltaTime;

                if (units[i].currentLifetime >= units[i].maxLifetime)
                {
                    RemoveUnit(i);
                    continue;
                }
            }

            //Has owner and owner is not there
            if (units[i].ownerIdx != ZERO_INDEX_USED_AS_INVALID && units[units[i].ownerIdx].type == UnitType.None)
            {
                RemoveUnit(i);
                continue;
            }

            if (units[i].isEnemy && units[i].type == UnitType.Ship)
            {
                if (units[i].isDead == false)
                    _aliveEnemyShipsIdxs.Add(i);
                else
                    _deadEnemyShipsIdxs.Add(i);
            }

            if (units[i].type == UnitType.Cannon)
            {
                _cannonsIdxs.Add(i);
            }

            if (units[i].type == UnitType.Tower)
            {
                playerTowerIdx = i;
            }

            if (units[i].type == UnitType.Projectile)
            {
                _projectilesIdxs.Add(i);
            }
        }

        //Is player dead or unitialized
        if (playerTowerIdx == ZERO_INDEX_USED_AS_INVALID || units[playerTowerIdx].isDead == true)
        {
            TextMeshProUGUI _gameOverLabel = CreateLabel(canvas, $"Game over! You've managed to destroy {enemyShipsDestroyed} ships\nPress 'R' to restart");
            _gameOverLabel.alignment = TextAlignmentOptions.Center;
            _gameOverLabel.fontSize = UI_GAME_OVER_SCREEN_FONT_SIZE;
            SetUIAnchorsCenter(_gameOverLabel.gameObject, Vector2.zero);
            isGameOver = true;
            return;
        }

        //Calculate current player upgrade values
        ushort playerBonusDamage = 0;
        float playerBonusAttackRate = 0;
        ushort playerBonusHealPerClick = 0;

        for (int i = 0; i < playerActions.Length; i++)
        {
            switch (playerActions[i].upgradeType)
            {
                case PlayerAction.UpgradeType.BonusDamage:
                    playerBonusDamage += (ushort)playerActions[i].currentBonus;
                    break;
                case PlayerAction.UpgradeType.AttackRate:
                    playerBonusAttackRate += playerActions[i].currentBonus;
                    break;
                case PlayerAction.UpgradeType.HealValue:
                    playerBonusHealPerClick += (ushort)playerActions[i].currentBonus;
                    break;
            }
        }

        foreach (ushort _shipIdx in _aliveEnemyShipsIdxs)
        {
            Vector3 _vectorToPlayerTower = unitObjects[playerTowerIdx].transform.position - unitObjects[_shipIdx].transform.position;
            Vector3 _directionToPlayerTower = _vectorToPlayerTower.normalized;
            float _distanceToPlayerTower = _vectorToPlayerTower.magnitude;

            if (_distanceToPlayerTower > SHIP_MAX_DISTANCE_FROM_TOWER)
            {
                unitObjects[_shipIdx].transform.rotation = Quaternion.RotateTowards(unitObjects[_shipIdx].transform.rotation, Quaternion.LookRotation(_directionToPlayerTower), units[_shipIdx].rotationSpeed * 0.5f * Time.deltaTime);
            }
            else if (_distanceToPlayerTower < SHIP_MIN_DISTANCE_FROM_TOWER)
            {
                unitObjects[_shipIdx].transform.rotation = Quaternion.RotateTowards(unitObjects[_shipIdx].transform.rotation, Quaternion.LookRotation(-_directionToPlayerTower), units[_shipIdx].rotationSpeed * 2f * Time.deltaTime);
            }

            unitObjects[_shipIdx].transform.position += unitObjects[_shipIdx].transform.forward * units[_shipIdx].movementSpeed * Time.deltaTime;
        }

        foreach (ushort _shipIdx in _deadEnemyShipsIdxs)
        {
            if (units[_shipIdx].deathAnimTime <= 0)
            {
                continue;
            }

            if (units[_shipIdx].deathTimer >= units[_shipIdx].deathAnimTime)
            {
                RemoveUnit(_shipIdx);
                continue;
            }

            unitObjects[_shipIdx].transform.position += Vector3.down * Time.deltaTime * units[_shipIdx].deathSinkDistance / units[_shipIdx].deathAnimTime;
            units[_shipIdx].deathTimer += Time.deltaTime;
        }

        enemyShipSpawnTimer += Time.deltaTime;

        float _timeBetweenSpawns = Mathf.Max(INITIAL_TIME_BETWEEN_NEW_SHIP_SPAWNS - (enemyShipsSpawned / DECREASE_SPAWN_TIME_EVERY_X_SHIPS * DECREASE_SPAWN_TIME_VALUE), MIN_SPAWN_TIME_VALUE);

        if (enemyShipSpawnTimer >= _timeBetweenSpawns)
        {
            enemyShipsSpawned += 1;
            enemyShipSpawnTimer = 0f;

            Vector3 _spawnPoint = unitObjects[playerTowerIdx].transform.position + SHIP_SPAWN_DISTANCE * new Vector3(UnityEngine.Random.insideUnitCircle.x, 0f, UnityEngine.Random.insideUnitCircle.y).normalized;
            Unit _shipData = ENEMY_SHIP;
            _shipData.maxHealth += (ushort)(enemyShipsSpawned * SHIP_HEALTH_INCREMENT);

            ushort _spawnedShipIdx = SpawnUnitFromPrefabAndReturnId(shipPrefab, _shipData, _spawnPoint, Quaternion.identity);
            ValidPositions _possibleCannonPositions = unitObjects[_spawnedShipIdx].GetComponent<ValidPositions>();
            byte cannonSlots = (byte)Mathf.Min(1 + enemyShipsSpawned / INCEREASE_CANNON_COUNT_EVERY_X_SHIP_SPAWNS, MAX_CANNONS_COUNT_ON_A_SINGLE_SHIP);

            for (int i = 0; i < Mathf.Min(_possibleCannonPositions.validTransforms.Length, cannonSlots); i++)
            {
                ushort _spawnedCannon = SpawnUnitFromPrefabAndReturnId(cannonPrefab, STANDARD_CANNON, _possibleCannonPositions.validTransforms[i].position, Quaternion.identity);
                unitObjects[_spawnedCannon].transform.SetParent(unitObjects[_spawnedShipIdx].transform);
                units[_spawnedCannon].isEnemy = true;
                units[_spawnedCannon].ownerIdx = _spawnedShipIdx;
            }
        }

        foreach (ushort _cannonIdx in _cannonsIdxs)
        {
            if (units[_cannonIdx].type == UnitType.None)
                continue;

            ushort _ownerIdx = units[_cannonIdx].ownerIdx;

            if (_ownerIdx != ZERO_INDEX_USED_AS_INVALID && (units[_ownerIdx].type == UnitType.None || units[_ownerIdx].isDead == true))
            {
                continue;
            }

            if (units[_cannonIdx].isEnemy)
            {
                units[_cannonIdx].targetIdx = playerTowerIdx;
            }
            else
            {
                ushort _targetIdx = units[_cannonIdx].targetIdx;

                if (_targetIdx == ZERO_INDEX_USED_AS_INVALID || units[_targetIdx].health <= 0)
                {
                    if (_aliveEnemyShipsIdxs.Count <= 0)
                    {
                        continue;
                    }

                    units[_cannonIdx].targetIdx = _aliveEnemyShipsIdxs[UnityEngine.Random.Range(0, _aliveEnemyShipsIdxs.Count)];
                }
            }

            Vector3 _targetPos = unitObjects[units[_cannonIdx].targetIdx].transform.position;
            Vector3 _cannonPos = unitObjects[_cannonIdx].transform.position;
            Vector3 _directionTowardsTarget = (_targetPos - _cannonPos).normalized;
            unitObjects[_cannonIdx].transform.rotation = Quaternion.RotateTowards(unitObjects[_cannonIdx].transform.rotation, Quaternion.LookRotation(_directionTowardsTarget), Time.deltaTime * units[_cannonIdx].rotationSpeed);

            bool isEnemy = units[_cannonIdx].isEnemy;
            float rateOfAttacks = units[_cannonIdx].rateOfAttacks + (isEnemy ? 0 : playerBonusAttackRate);
            ushort damage = (ushort)(units[_cannonIdx].damage + (isEnemy ? 0 : playerBonusDamage));

            if (units[_cannonIdx].rateOfAttacks > 0f)
            {
                units[_cannonIdx].attackTimer += Time.deltaTime;
                if (units[_cannonIdx].attackTimer >= 1f / rateOfAttacks)
                {
                    units[_cannonIdx].attackTimer = 0f;
                    Unit _cannonballStruct = CANNONBALL;
                    _cannonballStruct.damage = damage;
                    _cannonballStruct.targetIdx = units[_cannonIdx].targetIdx;
                    SpawnUnitFromPrefabAndReturnId(cannonballPrefab, _cannonballStruct, _cannonPos + _directionTowardsTarget, Quaternion.LookRotation(_directionTowardsTarget));
                    PlaySFXRandomPitch(audioCannonShoot);
                }
            }
        }

        foreach (ushort _idx in _projectilesIdxs)
        {
            if (units[units[_idx].targetIdx].type == UnitType.None)
            {
                unitObjects[_idx].transform.position += unitObjects[_idx].transform.forward * Time.deltaTime * units[_idx].movementSpeed;
                continue;
            }

            Vector3 _directionToTarget = unitObjects[units[_idx].targetIdx].transform.position - unitObjects[_idx].transform.position;
            Vector3 _movementVector = _directionToTarget.normalized * units[_idx].movementSpeed * Time.deltaTime;
            float _distanceToTarget = _directionToTarget.magnitude;

            if (_distanceToTarget < _movementVector.magnitude)
            {
                ushort damage = units[_idx].damage;
                UnitType type = units[units[_idx].targetIdx].type;

                if (damage >= units[units[_idx].targetIdx].health)
                {
                    units[units[_idx].targetIdx].health = 0;
                }
                else
                {
                    units[units[_idx].targetIdx].health -= damage;
                }

                switch (type)
                {
                    case UnitType.Tower:
                        PlaySFXRandomPitch(audioStoneImpact);
                        break;
                    case UnitType.Ship:
                        PlaySFXRandomPitch(audioWoodImpact);
                        break;
                }

                SpawnDissapearingStatusText($"{damage}", unitObjects[units[_idx].targetIdx].transform.position);
                RemoveUnit(_idx);
            }
            else
            {
                unitObjects[_idx].transform.position += _movementVector;
            }
        }
        //Process dead units
        for (int i = 0; i < MAX_UNITS; i++)
        {
            if (units[i].isDead == false && units[i].maxHealth > 0 && units[i].health <= 0)
            {
                units[i].isDead = true;

                if (units[i].goldEarnedOnKill > 0)
                {
                    playerGold += units[i].goldEarnedOnKill;
                    SpawnDissapearingStatusText($"{ICON_STRINGS_RESOURCES[PlayerResourceType.GOLD]}{units[i].goldEarnedOnKill}", unitObjects[i].transform.position);
                }

                if (units[i].isEnemy)
                {
                    enemyShipsDestroyed += 1;
                }
            }
        }

        for (int i = 0; i < playerActions.Length; i++)
        {
            if (playerActions[i].hasInputToConsume == false)
            {
                continue;
            }

            playerActions[i].hasInputToConsume = false;

            if (isSpawningNewUnit == true || CanPlayerAfford(playerActions[i]) == false)
            {
                continue;
            }

            switch (playerActions[i].type)
            {
                case PlayerAction.PlayerActionType.BuyUnit:
                    PlayerSpendActionCost(playerActions[i]);
                    Time.timeScale = TIME_SCALE_SLOWMO;
                    isSpawningNewUnit = true;
                    Unit _unitData = new Unit();
                    GameObject _instantiatedPrefab = null;

                    switch (playerActions[i].unitType)
                    {
                        case UnitType.Cannon:
                            _unitData = STANDARD_CANNON;
                            _instantiatedPrefab = cannonPrefab;
                            break;
                    }
                    if (_unitData.type != UnitType.None && _instantiatedPrefab != null)
                    {
                        spawnedUnitGameObject = unitObjects[SpawnUnitFromPrefabAndReturnId(_instantiatedPrefab, _unitData, Vector3.zero, Quaternion.identity)];
                        spawnedUnitGameObject.GetComponent<Collider>().enabled = false;
                    }
                    break;
                case PlayerAction.PlayerActionType.Upgrade:
                    PlayerSpendActionCost(playerActions[i]);
                    playerActions[i].currentBonus += playerActions[i].bonusPerUpgrade;
                    playerActions[i].objectTextNameLabel.text = GetLabelStringForPlayerAction(playerActions[i]);
                    break;
            }
        }
        
        Ray _mouseRay = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        Physics.Raycast(_mouseRay, out raycastCache, RAYCAST_MAX_DISTANCE);

        //Inputs
        if (isSpawningNewUnit == true)
        {
            if (!raycastCache.transform)
            {
                return;
            }

            //Look to the left of the camera
            Vector3 _newUnitLookDirection = raycastCache.point - Camera.main.transform.right; 

            spawnedUnitGameObject.transform.position = raycastCache.point;
            spawnedUnitGameObject.transform.LookAt(_newUnitLookDirection,raycastCache.normal);

            if (mouseClick.WasPerformedThisFrame())
            {
                spawnedUnitGameObject.GetComponent<Collider>().enabled = true;
                isSpawningNewUnit = false;
                spawnedUnitGameObject = null;
                Time.timeScale = TIME_SCALE_DEFAULT;
            }
        }
        else if (mouseClick.WasPerformedThisFrame())
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return; //Clicked On UI Layer
            }

            Physics.Raycast(_mouseRay, out raycastCache, RAYCAST_MAX_DISTANCE, clickableLayerMask);

            if (raycastCache.transform)
            {
                int id = raycastCache.transform.GetComponent<ReferenceId>().id;
                switch (units[id].type)
                {
                    case UnitType.ClickableResource:
                        playerGold += units[id].goldGrantedOnClick;
                        playerMetal += units[id].metalGrantedOnClick;
                        playerStone += units[id].stoneGrantedOnClick;
                        playerWood += units[id].woodGrantedOnClick;

                        if (units[id].goldGrantedOnClick > 0)
                        {
                            SpawnDissapearingStatusText($"{ICON_STRINGS_RESOURCES[PlayerResourceType.GOLD]}{units[id].goldGrantedOnClick}", raycastCache.point);
                        }

                        if (units[id].metalGrantedOnClick > 0)
                        {
                            SpawnDissapearingStatusText($"{ICON_STRINGS_RESOURCES[PlayerResourceType.METAL]}{units[id].metalGrantedOnClick}", raycastCache.point);
                        }

                        if (units[id].woodGrantedOnClick > 0)
                        {
                            SpawnDissapearingStatusText($"{ICON_STRINGS_RESOURCES[PlayerResourceType.WOOD]}{units[id].woodGrantedOnClick}", raycastCache.point);
                        }

                        if (units[id].stoneGrantedOnClick > 0)
                        {
                            SpawnDissapearingStatusText($"{ICON_STRINGS_RESOURCES[PlayerResourceType.STONE]}{units[id].stoneGrantedOnClick}", raycastCache.point);
                        }
                        break;
                    case UnitType.Tower:
                        ushort _healed = (ushort)(PLAYER_BASE_HEAL_VALUE + playerBonusHealPerClick);
                        units[id].health = (ushort)Mathf.Min(units[id].health + _healed, units[id].maxHealth);
                        SpawnDissapearingStatusText($"{ICON_STRING_HEALTH}{_healed}", raycastCache.point);
                        break;
                }
            }
        }

        //Update UI
        playerResourcesLabel.SetText(GetPlayerResourcesString());

        for (byte i = 0; i < healthbars.Length; i++)
        {
            ushort _unitIdx = healthbars[i].unitIdx;

            if (_unitIdx == ZERO_INDEX_USED_AS_INVALID)
            {
                continue;
            }

            if (units[_unitIdx].isDead)
            {
                HealthbarRemove(i);
                continue;
            }

            float _percentHealth = (float)units[_unitIdx].health / units[_unitIdx].maxHealth;
            Vector2 _hpbarSize = healthbars[i].healthBarBackground.rectTransform.sizeDelta;
            healthbars[i].healthbarForeground.rectTransform.sizeDelta = new Vector2(_percentHealth * _hpbarSize.x, _hpbarSize.y);
            healthbars[i].healthBarBackground.rectTransform.position = Camera.main.WorldToScreenPoint(unitObjects[_unitIdx].transform.position + Vector3.up * UI_HEALTHBAR_VERTICAL_OFFSET);
        }

        for (int i = 0; i < dissapearingTexts.Length; i++)
        {
            if (dissapearingTexts[i].animationTimer >= dissapearingTexts[i].animationDuration)
            {
                if (dissapearingTexts[i].textObject != null && dissapearingTexts[i].textObject.color == dissapearingTexts[i].endColor)
                {
                    dissapearingTexts[i].textObject.color = Color.clear;
                }
                continue;
            }

            dissapearingTexts[i].animationTimer += Time.deltaTime;
            dissapearingTexts[i].textObject.transform.position += dissapearingTexts[i].movementSpeed * dissapearingTexts[i].movementDirection * Time.deltaTime;
            float _normalizedT = Mathf.Min(1f, dissapearingTexts[i].animationTimer / dissapearingTexts[i].animationDuration);
            dissapearingTexts[i].textObject.transform.localScale = Vector3.one * Mathf.Lerp(dissapearingTexts[i].startScale, dissapearingTexts[i].endScale, _normalizedT);
            dissapearingTexts[i].textObject.color = Color.Lerp(dissapearingTexts[i].startColor, dissapearingTexts[i].endColor, _normalizedT);
        }
    }

    private void OnPlayerActionClicked(ushort _idx)
    {
        playerActions[_idx].hasInputToConsume = true;
    }

    //Unit Lifecycle
    private ushort SpawnUnitFromPrefabAndReturnId(GameObject _prefab, Unit _unit, Vector3 _position, Quaternion _rotation)
    {
        GameObject _instance = Instantiate(_prefab, _position, _rotation, transform);
        return AddExistingSceneUnit(_instance, _unit);
    }

    private ushort AddExistingSceneUnit(GameObject _gameObject, Unit _unit)
    {
        if (unitFreeSlotCount == 0)
        {
            //At this point fps are dead anyway.
            return ZERO_INDEX_USED_AS_INVALID;
        }

        unitFreeSlotCount -= 1;
        ushort _unitIdx = unitFreeSlotsIndexes[unitFreeSlotCount];
        units[_unitIdx] = _unit;
        unitObjects[_unitIdx] = _gameObject;

        ReferenceId unitId = _gameObject.AddComponent<ReferenceId>();
        unitId.id = _unitIdx;

        if (_unit.maxHealth > 0)
        {
            units[_unitIdx].health = _unit.maxHealth;
            HealthbarCreateForUnit(_unitIdx);
        }
        return _unitIdx;
    }

    private void RemoveUnit(ushort _idx)
    {
        Destroy(unitObjects[_idx]);
        unitObjects[_idx] = null;
        units[_idx].type = UnitType.None;
    }

    //Gameplay
    private bool CanPlayerAfford(PlayerAction _action)
    {
        return _action.costInWood <= playerWood && _action.costInStone <= playerStone && _action.costInMetal <= playerMetal && _action.costInGold <= playerGold;
    }

    private void PlayerSpendActionCost(PlayerAction _action)
    {
        playerGold -= _action.costInGold;
        playerMetal -= _action.costInMetal;
        playerStone -= _action.costInStone;
        playerWood -= _action.costInWood;
    }

    //UI
    private void HealthbarCreateForUnit(ushort _unitIdx)
    {
        if (availableHealthbarsIndexes.Count > 0)
        {
            byte _healthbarIdx = availableHealthbarsIndexes[availableHealthbarsIndexes.Count - 1];
            healthbars[_healthbarIdx].unitIdx = _unitIdx;
            healthbars[_healthbarIdx].healthBarBackground.gameObject.SetActive(true);
            availableHealthbarsIndexes.RemoveAt(availableHealthbarsIndexes.Count - 1);
        }
    }

    private void HealthbarRemove(byte _healthbarIdx)
    {
        healthbars[_healthbarIdx].healthBarBackground.gameObject.SetActive(false);
        availableHealthbarsIndexes.Add(_healthbarIdx);
        healthbars[_healthbarIdx].unitIdx = ZERO_INDEX_USED_AS_INVALID;
    }

    public Button CreateTextureButton(Sprite _icon, Color _bgColor, Canvas _canvas)
    {
        Button _button = Instantiate(buttonPrefab);
        _button.transform.SetParent(_canvas.transform);
        _button.transform.localScale = Vector3.one;
        Image _background = _button.transform.GetChild(0).GetComponent<Image>();
        _background.color = _bgColor;

        Image _iconImg = _button.transform.GetChild(1).GetComponent<Image>();
        _iconImg.sprite = _icon;

        return _button;
    }

    public TextMeshProUGUI CreateLabel(Canvas _canvas, string _text = "")
    {
        TextMeshProUGUI _textMesh = Instantiate(labelPrefab);
        _textMesh.transform.SetParent(_canvas.transform);
        _textMesh.transform.localScale = Vector3.one;
        _textMesh.SetText(_text);
        return _textMesh;
    }

    private string GetLabelStringForPlayerAction(PlayerAction _action)
    {
        string _result = "";

        switch (_action.type)
        {
            case PlayerAction.PlayerActionType.Upgrade:
                _result += _action.nameLabel + $" - (Current Bonus :{_action.currentBonus})" + "\n";
                _result += GetCostStringForAction(_action) + "\n";
                break;

            case PlayerAction.PlayerActionType.BuyUnit:
                _result += _action.nameLabel + "\n";
                _result += GetCostStringForAction(_action) + "\n";
                break;
        }

        return _result;
    }

    private string GetCostStringForAction(PlayerAction _action)
    {
        string _result = "";

        if (_action.costInWood > 0)
        {
            _result += $"{ICON_STRINGS_RESOURCES[PlayerResourceType.WOOD]}{_action.costInWood} ";
        }
        if (_action.costInGold > 0)
        {
            _result += $"{ICON_STRINGS_RESOURCES[PlayerResourceType.GOLD]}{_action.costInGold} ";
        }
        if (_action.costInStone > 0)
        {
            _result += $"{ICON_STRINGS_RESOURCES[PlayerResourceType.STONE]}{_action.costInStone} ";
        }
        if (_action.costInMetal > 0)
        {
            _result += $"{ICON_STRINGS_RESOURCES[PlayerResourceType.METAL]}{_action.costInMetal} ";
        }

        return _result;
    }

    private string GetPlayerResourcesString()
    {
        return $"Resources: {ICON_STRINGS_RESOURCES[PlayerResourceType.GOLD]}{playerGold} {ICON_STRINGS_RESOURCES[PlayerResourceType.WOOD]}{playerWood} {ICON_STRINGS_RESOURCES[PlayerResourceType.STONE]}{playerStone} {ICON_STRINGS_RESOURCES[PlayerResourceType.METAL]}{playerMetal}";
    }

        public void SetUIAnchorsBottomRight(GameObject _uiElement, Vector2 _offset)
    {
        RectTransform uitransform = _uiElement.GetComponent<RectTransform>();

        uitransform.anchorMin = new Vector2(1, 0);
        uitransform.anchorMax = new Vector2(1, 0);
        uitransform.pivot = new Vector2(1, 0);
        uitransform.anchoredPosition = _offset;
    }

    public void SetUIAnchorsCenter(GameObject _uiElement, Vector2 _offset)
    {
        RectTransform uitransform = _uiElement.GetComponent<RectTransform>();

        uitransform.anchorMin = new Vector2(.5f, .5f);
        uitransform.anchorMax = new Vector2(.5f, .5f);
        uitransform.pivot = new Vector2(.5f, .5f);
        uitransform.anchoredPosition = _offset;
    }

    public void SetUIAnchorsTopRight(GameObject _uiElement, Vector2 _offset)
    {
        RectTransform uitransform = _uiElement.GetComponent<RectTransform>();

        uitransform.anchorMin = new Vector2(1, 1);
        uitransform.anchorMax = new Vector2(1, 1);
        uitransform.pivot = new Vector2(1, 1);
        uitransform.anchoredPosition = _offset;
    }

    public void SpawnDissapearingStatusText(string _content, Vector3 _globalPos)
    {
        TextMeshProUGUI _textMeshObject = null;

        if (dissapearingTextsNextIdx == byte.MaxValue)
        {
            dissapearingTextsNextIdx = 0;
        }

        if (dissapearingTexts[dissapearingTextsNextIdx].textObject == null)
        {
            _textMeshObject = CreateLabel(canvas);
            _textMeshObject.alignment = TextAlignmentOptions.Center;
        }
        else
        {
            _textMeshObject = dissapearingTexts[dissapearingTextsNextIdx].textObject;
        }

        _textMeshObject.SetText(_content);

        StatusChangeDissapearingText _dissapearingTextStruct = new StatusChangeDissapearingText();
        _dissapearingTextStruct.textObject = _textMeshObject;
        _dissapearingTextStruct.animationDuration = .4f;
        _dissapearingTextStruct.endColor = new Color(1f, 1f, 1f, .5f);
        _dissapearingTextStruct.startColor = Color.white;
        _dissapearingTextStruct.startScale = 0.25f;
        _dissapearingTextStruct.endScale = 2f;
        _dissapearingTextStruct.movementSpeed = 350f;
        _dissapearingTextStruct.movementDirection = Vector3.up;

        _textMeshObject.transform.position = Camera.main.WorldToScreenPoint(_globalPos);
        _textMeshObject.color = _dissapearingTextStruct.startColor;
        _textMeshObject.transform.localScale = Vector3.one * _dissapearingTextStruct.startScale;
        dissapearingTexts[dissapearingTextsNextIdx] = _dissapearingTextStruct;
        dissapearingTextsNextIdx += 1;
    }

    //Audio
    private void PlaySFXRandomPitch(AudioClip _clip, float _maxPitchOffset = 0.1f)
    {
        const float _DEFAULT_PITCH = 1f;

        audioSourceSFX.pitch = UnityEngine.Random.Range(_DEFAULT_PITCH - _maxPitchOffset, _DEFAULT_PITCH + _maxPitchOffset);
        audioSourceSFX.PlayOneShot(_clip);
    }
}