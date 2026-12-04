using System.Collections.Generic;
using Core;
using Procedural;
using UnityEngine;

namespace Gameplay
{
    public enum PowerupType
    {
        Fireball,
        Life,
        Invincible
    }

    public class EnhancedMeshGenerator : MonoBehaviour
    {
        [Header("Systems")]
        public GameplayManager gameplayManager;

        [Header("Level Texture Parsing Colors")]
        public Texture2D levelMap;
        public Color airColor = Color.white;
        public Color blockColor = Color.black;
        public Color playerSpawnColor = Color.blue;
        public Color enemyColor = Color.red;
        public Color spikeColor = Color.gray;
        public Color flagColor = Color.green;
        [Space(5)]
        public Color powerupFireballMapColor = Color.yellow;
        public Color powerupLifeMapColor = Color.magenta;
        public Color powerupInvincibleMapColor = Color.cyan;
        [Range(0f, 1f)] public float colorTolerance = 0.1f;

        [Header("Entity Render Colors")]
        public Color blockRenderColor = Color.white;
        public Color playerRenderColor = Color.blue;
        public Color playerInvincibleRenderColor = Color.yellow;
        public Color playerFireRenderColor = new Color(1f, 0.5f, 0f);
        public Color enemyRenderColor = Color.red;
        public Color spikeRenderColor = Color.gray;
        public Color flagRenderColor = Color.green;
        public Color fireballProjectileRenderColor = new Color(1f, 0.5f, 0f);
        [Space(5)]
        public Color powerupFireballRenderColor = Color.yellow;
        public Color powerupLifeRenderColor = Color.magenta;
        public Color powerupInvincibleRenderColor = Color.cyan;

        [Header("Rendering")]
        public Material material;
        public float width = 1f;
        public float height = 1f;
        public float depth = 1f;

        [Header("Player Settings")]
        public float movementSpeed = 5f;
        public float gravity = 15f;
        public float fallGravityMultiplier = 2f;
        public float jumpForce = 8f;
        public float coyoteTime = 0.2f;
        public float jumpBufferTime = 0.2f;
        public float invincibilityDuration = 10f;

        [Header("Enemy Settings")]
        public float enemySpeed = 2f;

        [Header("Fireball Settings")]
        public int maxFireballs = 2;
        public float fireballSpeed = 10f;
        public float fireballGravity = 25f;
        public float fireballBounceForce = 8f;
        public float fireballRotationSpeed = 720f;
        public Vector3 fireballSpawnOffset = new Vector3(0f, -0.5f, 0f);

        [Header("Camera")]
        public PlayerCameraFollow cameraFollow;

        [Header("Culling & Distance Scaling")]
        public float dotProductThreshold = 0.4f;
        public float fadeStartDistance = 25f;
        public float fadeEndDistance = 35f;

        [Header("World Layout")]
        public float tileSize = 1f;
        public float constantZPosition = 0f;

        private BoxWorld _world;
        private PlayerController _player;

        // Renderers
        private InstancedBoxRenderer _blockRenderer;
        private InstancedBoxRenderer _playerRenderer;
        private InstancedBoxRenderer _playerInvincibleRenderer;
        private InstancedBoxRenderer _playerFireRenderer;
        private InstancedBoxRenderer _enemyRenderer;
        private InstancedBoxRenderer _flagRenderer;
        private InstancedBoxRenderer _spikeRenderer;
        private InstancedBoxRenderer _projectileRenderer;
        private InstancedBoxRenderer _puFireballRenderer;
        private InstancedBoxRenderer _puLifeRenderer;
        private InstancedBoxRenderer _puInvincibleRenderer;

        // Reusable Frame Buffers (Zero-Allocation per frame)
        private readonly List<Matrix4x4> _blockMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _playerMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _playerInvincMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _playerFireMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _enemyMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _flagMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _projectileMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _puFireballMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _puLifeMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _puInvincMats = new List<Matrix4x4>();
        private readonly List<Matrix4x4> _culledSpikeMats = new List<Matrix4x4>();
        private bool[] _matrixClaimed = new bool[256];

        // Entity Tracking
        private readonly List<Matrix4x4> _spikeMatrices = new List<Matrix4x4>();
        private readonly HashSet<int> _enemyEntityIds = new HashSet<int>();
        private readonly HashSet<int> _projectileEntityIds = new HashSet<int>();
        private readonly Dictionary<int, PowerupType> _activePowerups = new Dictionary<int, PowerupType>();
        private readonly List<EnemyController> _enemies = new List<EnemyController>();
        private readonly List<FireballController> _projectiles = new List<FireballController>();
        private readonly List<int> _spawnedEnemyIdsBuffer = new List<int>();
        private readonly List<int> _spawnedPowerupIdsBuffer = new List<int>();

        // Cached Level Data
        private TileType[,] _cachedLevelData;
        private Vector3 _cachedPlayerStart;
        private Dictionary<Vector3, PowerupType> _cachedPowerupsMap;

        private void Start()
        {
            if (levelMap == null) return;

            SetupCamera();
            InitializeRenderers();

            _cachedLevelData = ParseTextureToLevelData(levelMap, tileSize, out _cachedPlayerStart, out _cachedPowerupsMap);
            BuildStaticSpikeMatrices();
            SetupLevel();
        }

        private void InitializeRenderers()
        {
            Mesh boxMesh = ProceduralMeshBuilder.BuildBox(new Vector3(width, height, depth));
            Mesh pyramidMesh = ProceduralMeshBuilder.BuildPyramid(Vector3.one * tileSize);
            Mesh sphereMesh = ProceduralMeshBuilder.BuildSphere(24, 24, tileSize * 0.5f);

            _blockRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(blockRenderColor));
            _playerRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerRenderColor));
            _playerInvincibleRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerInvincibleRenderColor));
            _playerFireRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerFireRenderColor));
            _enemyRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(enemyRenderColor));
            _flagRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(flagRenderColor));
            _spikeRenderer = new InstancedBoxRenderer(pyramidMesh, CreateColoredMaterial(spikeRenderColor));
            _projectileRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(fireballProjectileRenderColor));

            _puFireballRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupFireballRenderColor));
            _puLifeRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupLifeRenderColor));
            _puInvincibleRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupInvincibleRenderColor));
        }

        private void BuildStaticSpikeMatrices()
        {
            _spikeMatrices.Clear();
            int rows = _cachedLevelData.GetLength(0);
            int cols = _cachedLevelData.GetLength(1);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    if (_cachedLevelData[y, x] == TileType.Spike)
                    {
                        Vector3 position = new Vector3(x * tileSize, (rows - y) * tileSize, constantZPosition);
                        _spikeMatrices.Add(Matrix4x4.TRS(position, Quaternion.identity, Vector3.one));
                    }
                }
            }
        }

        private void SetupLevel()
        {
            _world?.Clear();
            _world = new BoxWorld(width, height, depth);

            _enemyEntityIds.Clear();
            _enemies.Clear();
            _projectileEntityIds.Clear();
            _projectiles.Clear();
            _activePowerups.Clear();

            _world.CreatePlayer(_cachedPlayerStart);
            _world.GenerateLevel(_cachedLevelData, tileSize, new Vector3(0f, 0f, constantZPosition), _spawnedEnemyIdsBuffer, _spawnedPowerupIdsBuffer);

            MapPowerupEntities();

            for (int i = 0; i < _spawnedEnemyIdsBuffer.Count; i++)
            {
                int id = _spawnedEnemyIdsBuffer[i];
                _enemyEntityIds.Add(id);
                _enemies.Add(new EnemyController(_world, id, enemySpeed));
            }

            BindPlayerEvents();
        }

        private void MapPowerupEntities()
        {
            for (int i = 0; i < _spawnedPowerupIdsBuffer.Count; i++)
            {
                int pId = _spawnedPowerupIdsBuffer[i];
                if (!_world.TryGetEntity(pId, out BoxEntity pEntity)) continue;

                Vector3 actualPos = pEntity.Position;
                PowerupType matchedType = PowerupType.Fireball;
                float minDistanceSqr = float.MaxValue;

                foreach (var kvp in _cachedPowerupsMap)
                {
                    float distSqr = (actualPos - kvp.Key).sqrMagnitude;
                    if (distSqr < minDistanceSqr)
                    {
                        minDistanceSqr = distSqr;
                        matchedType = kvp.Value;
                    }
                }
                _activePowerups[pId] = matchedType;
            }
        }

        private void BindPlayerEvents()
        {
            _player = new PlayerController(_world, cameraFollow, _cachedPlayerStart, movementSpeed, gravity, fallGravityMultiplier, jumpForce, coyoteTime, jumpBufferTime);

            if (gameplayManager != null)
            {
                gameplayManager.onTimeOut.RemoveAllListeners();
                gameplayManager.onTimeOut.AddListener(() =>
                {
                    if (!_player.IsDead && !_player.HasWon)
                        _player.Die();
                });
            }

            _player.OnDie += () =>
            {
                if (gameplayManager != null)
                {
                    gameplayManager.LoseLife();
                    if (gameplayManager.CurrentLives > 0) SetupLevel();
                    else _player.IsDead = true;
                }
                else
                {
                    SetupLevel();
                }
            };

            _player.OnPowerupCollected += (powerupId) =>
            {
                if (!_activePowerups.TryGetValue(powerupId, out PowerupType type)) return;

                _activePowerups.Remove(powerupId);
                switch (type)
                {
                    case PowerupType.Life:
                        if (gameplayManager != null) gameplayManager.AddLife();
                        break;
                    case PowerupType.Fireball:
                        _player.HasFirePower = true;
                        break;
                    case PowerupType.Invincible:
                        _player.SetInvincible(invincibilityDuration);
                        break;
                }
            };

            _player.OnWin += () =>
            {
                if (gameplayManager != null) gameplayManager.WinGame();
            };

            _player.OnShoot += (spawnPos, direction) =>
            {
                if (_projectiles.Count >= maxFireballs) return;

                Vector3 adjustedSpawnPos = spawnPos + new Vector3(fireballSpawnOffset.x * Mathf.Sign(direction), fireballSpawnOffset.y, fireballSpawnOffset.z);
                int projId = _world.SpawnProjectile(adjustedSpawnPos);
                _projectileEntityIds.Add(projId);

                _world.SetRotation(projId, new Vector3(0f, 0f, -direction * fireballRotationSpeed));
                _projectiles.Add(new FireballController(_world, projId, adjustedSpawnPos, direction, fireballSpeed, fireballGravity, fireballBounceForce));
            };
        }

        private void Update()
        {
            if (_player == null || _world == null) return;

            float dt = Time.deltaTime;
            _player.Tick(dt);
            if (_player.HasWon) return;

            for (int i = 0; i < _enemies.Count; i++)
                _enemies[i].Tick(dt);

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (!_projectiles[i].Tick(dt))
                {
                    _projectileEntityIds.Remove(_projectiles[i].EntityId);
                    _projectiles.RemoveAt(i);
                }
            }

            _world.Tick(dt, Time.unscaledTime);
            CollisionManager.Instance.PerformCollisionChecks();

            RenderWorld();
        }

        private void RenderWorld()
        {
            _blockMats.Clear();
            _playerMats.Clear();
            _playerInvincMats.Clear();
            _playerFireMats.Clear();
            _enemyMats.Clear();
            _flagMats.Clear();
            _projectileMats.Clear();
            _puFireballMats.Clear();
            _puLifeMats.Clear();
            _puInvincMats.Clear();
            _culledSpikeMats.Clear();

            List<Matrix4x4> worldMatrices = _world.Matrices;
            if (_matrixClaimed.Length < worldMatrices.Count)
                _matrixClaimed = new bool[Mathf.NextPowerOfTwo(worldMatrices.Count)];
            else
                System.Array.Clear(_matrixClaimed, 0, worldMatrices.Count);

            Vector3 camPos = cameraFollow.transform.position;
            Vector3 camForward = cameraFollow.transform.forward;

            // Player
            var activePlayerList = _player.IsInvincible ? _playerInvincMats : (_player.HasFirePower ? _playerFireMats : _playerMats);
            ClaimAndCullMatrix(_world.PlayerId, activePlayerList, worldMatrices, camPos, camForward);

            // Flag
            ClaimAndCullMatrix(_world.FlagId, _flagMats, worldMatrices, camPos, camForward);

            // Enemies & Projectiles
            foreach (int eId in _enemyEntityIds)
                ClaimAndCullMatrix(eId, _enemyMats, worldMatrices, camPos, camForward);

            foreach (int projId in _projectileEntityIds)
                ClaimAndCullMatrix(projId, _projectileMats, worldMatrices, camPos, camForward);

            // Powerups
            foreach (var kvp in _activePowerups)
            {
                var targetList = kvp.Value switch
                {
                    PowerupType.Fireball => _puFireballMats,
                    PowerupType.Life => _puLifeMats,
                    _ => _puInvincMats
                };
                ClaimAndCullMatrix(kvp.Key, targetList, worldMatrices, camPos, camForward);
            }

            // Remaining unclaimed entities are environment blocks (excluding hidden spikes)
            for (int i = 0; i < worldMatrices.Count; i++)
            {
                if (_matrixClaimed[i]) continue;
                if (TryGetCulledMatrix(worldMatrices[i], camPos, camForward, out Matrix4x4 culledMat))
                    _blockMats.Add(culledMat);
            }

            // Static Spikes
            for (int i = 0; i < _spikeMatrices.Count; i++)
            {
                if (TryGetCulledMatrix(_spikeMatrices[i], camPos, camForward, out Matrix4x4 culledMat))
                    _culledSpikeMats.Add(culledMat);
            }

            _blockRenderer.Render(_blockMats);
            _playerRenderer.Render(_playerMats);
            _playerInvincibleRenderer.Render(_playerInvincMats);
            _playerFireRenderer.Render(_playerFireMats);
            _enemyRenderer.Render(_enemyMats);
            _flagRenderer.Render(_flagMats);
            _projectileRenderer.Render(_projectileMats);
            _puFireballRenderer.Render(_puFireballMats);
            _puLifeRenderer.Render(_puLifeMats);
            _puInvincibleRenderer.Render(_puInvincMats);
            _spikeRenderer.Render(_culledSpikeMats);
        }

        private void ClaimAndCullMatrix(int entityId, List<Matrix4x4> targetList, List<Matrix4x4> worldMatrices, Vector3 camPos, Vector3 camForward)
        {
            if (!_world.TryGetEntity(entityId, out BoxEntity entity)) return;
            if (entity.MatrixIndex < 0 || entity.MatrixIndex >= worldMatrices.Count) return;

            if (TryGetCulledMatrix(worldMatrices[entity.MatrixIndex], camPos, camForward, out Matrix4x4 culledMat))
                targetList.Add(culledMat);

            _matrixClaimed[entity.MatrixIndex] = true;
        }

        private bool TryGetCulledMatrix(Matrix4x4 originalMatrix, Vector3 camPos, Vector3 camForward, out Matrix4x4 result)
        {
            Vector3 scale = originalMatrix.lossyScale;
            if (scale.sqrMagnitude <= 0.0001f)
            {
                result = default;
                return false;
            }

            Vector3 pos = originalMatrix.GetColumn(3);
            Vector3 dir = pos - camPos;
            float dist = dir.magnitude;
            float scaleMultiplier = 1f;

            if (dist > 0.1f)
            {
                float dot = Vector3.Dot(camForward, dir / dist);
                if (dot < dotProductThreshold || dist > fadeEndDistance)
                {
                    result = default;
                    return false;
                }

                if (dist > fadeStartDistance)
                {
                    scaleMultiplier = 1f - ((dist - fadeStartDistance) / (fadeEndDistance - fadeStartDistance));
                }
            }

            if (scaleMultiplier <= 0.001f)
            {
                result = default;
                return false;
            }

            if (scaleMultiplier >= 0.999f)
            {
                result = originalMatrix;
                return true;
            }

            result = Matrix4x4.TRS(pos, originalMatrix.rotation, scale * scaleMultiplier);
            return true;
        }

        private Material CreateColoredMaterial(Color color)
        {
            return new Material(material)
            {
                color = color,
                enableInstancing = true
            };
        }

        private TileType[,] ParseTextureToLevelData(Texture2D tex, float currentTileSize, out Vector3 spawnPos, out Dictionary<Vector3, PowerupType> parsedPowerupsMap)
        {
            int w = tex.width;
            int h = tex.height;
            var mapData = new TileType[h, w];
            parsedPowerupsMap = new Dictionary<Vector3, PowerupType>();
            spawnPos = new Vector3(2f * currentTileSize, 10f * currentTileSize, constantZPosition);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color pixelColor = tex.GetPixel(x, y);
                    int arrayY = (h - 1) - y;
                    float worldY = (h - arrayY) * currentTileSize;
                    Vector3 worldPos = new Vector3(x * currentTileSize, worldY, constantZPosition);

                    if (pixelColor.a < 0.1f || IsColorMatch(pixelColor, airColor))
                        mapData[arrayY, x] = TileType.Air;
                    else if (IsColorMatch(pixelColor, blockColor))
                        mapData[arrayY, x] = TileType.Block;
                    else if (IsColorMatch(pixelColor, enemyColor))
                        mapData[arrayY, x] = TileType.Enemy;
                    else if (IsColorMatch(pixelColor, spikeColor))
                        mapData[arrayY, x] = TileType.Spike;
                    else if (IsColorMatch(pixelColor, flagColor))
                        mapData[arrayY, x] = TileType.Flag;
                    else if (IsColorMatch(pixelColor, playerSpawnColor))
                    {
                        mapData[arrayY, x] = TileType.Air;
                        spawnPos = worldPos;
                    }
                    else if (IsColorMatch(pixelColor, powerupFireballMapColor))
                    {
                        mapData[arrayY, x] = TileType.Powerup;
                        parsedPowerupsMap[worldPos] = PowerupType.Fireball;
                    }
                    else if (IsColorMatch(pixelColor, powerupLifeMapColor))
                    {
                        mapData[arrayY, x] = TileType.Powerup;
                        parsedPowerupsMap[worldPos] = PowerupType.Life;
                    }
                    else if (IsColorMatch(pixelColor, powerupInvincibleMapColor))
                    {
                        mapData[arrayY, x] = TileType.Powerup;
                        parsedPowerupsMap[worldPos] = PowerupType.Invincible;
                    }
                }
            }

            return mapData;
        }

        private bool IsColorMatch(Color c1, Color c2) =>
            Mathf.Abs(c1.r - c2.r) <= colorTolerance &&
            Mathf.Abs(c1.g - c2.g) <= colorTolerance &&
            Mathf.Abs(c1.b - c2.b) <= colorTolerance;

        private void SetupCamera()
        {
            if (cameraFollow != null) return;

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                cameraFollow = mainCamera.GetComponent<PlayerCameraFollow>() ?? mainCamera.gameObject.AddComponent<PlayerCameraFollow>();
            }
            else
            {
                var cameraObj = new GameObject("PlayerCamera");
                Camera cam = cameraObj.AddComponent<Camera>();
                cam.tag = "MainCamera";
                cameraFollow = cameraObj.AddComponent<PlayerCameraFollow>();
            }

            cameraFollow.offset = new Vector3(0f, 0f, -15f);
            cameraFollow.smoothSpeed = 0.1f;
        }
    }
}