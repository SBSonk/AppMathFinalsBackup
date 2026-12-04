using System.Collections.Generic;
using Core;
using Procedural;
using UnityEngine;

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
    public float dotProductThreshold = 0.4f; // View cone (lower means wider view)
    public float fadeStartDistance = 25f;    // Distance where objects start scaling down
    public float fadeEndDistance = 35f;      // Distance where scale hits 0 (fully culled)

    [Header("World Layout")]
    public float tileSize = 1f; 
    public float constantZPosition = 0f;

    private BoxWorld world;
    private PlayerController player;
    
    // Dedicated Renderers
    private InstancedBoxRenderer blockRenderer;
    private InstancedBoxRenderer playerRenderer;
    private InstancedBoxRenderer playerInvincibleRenderer;
    private InstancedBoxRenderer playerFireRenderer;
    private InstancedBoxRenderer enemyRenderer;
    private InstancedBoxRenderer flagRenderer;
    private InstancedBoxRenderer spikeRenderer;
    private InstancedBoxRenderer projectileRenderer;
    
    private InstancedBoxRenderer puFireballRenderer;
    private InstancedBoxRenderer puLifeRenderer;
    private InstancedBoxRenderer puInvincibleRenderer;
    
    // Tracking lists & sets
    private List<Matrix4x4> spikeMatrices = new List<Matrix4x4>();
    private HashSet<int> enemyEntityIds = new HashSet<int>();
    private HashSet<int> projectileEntityIds = new HashSet<int>();
    private Dictionary<int, PowerupType> activePowerups = new Dictionary<int, PowerupType>();
    
    private List<EnemyController> enemies = new List<EnemyController>();
    private List<FireballController> projectiles = new List<FireballController>();

    // Cached Level Data
    private int[,] cachedLevelData;
    private Vector3 cachedPlayerStart;
    private Dictionary<Vector3, PowerupType> cachedPowerupsMap;

    void Start()
    {
        if (levelMap == null) return;
        SetupCamera();

        Mesh boxMesh = ProceduralMeshBuilder.BuildBox(new Vector3(width, height, depth));
        Mesh pyramidMesh = ProceduralMeshBuilder.BuildPyramid(new Vector3(tileSize, tileSize, tileSize));
        Mesh sphereMesh = ProceduralMeshBuilder.BuildSphere(24, 24, tileSize * 0.5f);

        blockRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(blockRenderColor));
        playerRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerRenderColor));
        playerInvincibleRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerInvincibleRenderColor));
        playerFireRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(playerFireRenderColor));
        enemyRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(enemyRenderColor));
        flagRenderer = new InstancedBoxRenderer(boxMesh, CreateColoredMaterial(flagRenderColor));
        spikeRenderer = new InstancedBoxRenderer(pyramidMesh, CreateColoredMaterial(spikeRenderColor));
        projectileRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(fireballProjectileRenderColor));
        
        puFireballRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupFireballRenderColor));
        puLifeRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupLifeRenderColor));
        puInvincibleRenderer = new InstancedBoxRenderer(sphereMesh, CreateColoredMaterial(powerupInvincibleRenderColor));

        cachedLevelData = ParseTextureToLevelData(levelMap, tileSize, out cachedPlayerStart, out cachedPowerupsMap);
        
        spikeMatrices.Clear();
        for (int y = 0; y < cachedLevelData.GetLength(0); y++)
        {
            for (int x = 0; x < cachedLevelData.GetLength(1); x++)
            {
                if (cachedLevelData[y, x] == 4) 
                {
                    Vector3 position = new Vector3(x * tileSize, (cachedLevelData.GetLength(0) - y) * tileSize, 0) + new Vector3(0, 0, constantZPosition);
                    spikeMatrices.Add(Matrix4x4.TRS(position, Quaternion.identity, Vector3.one));
                }
            }
        }

        SetupLevel();
    }

    private void SetupLevel()
    {
        // FIX: Clear the old singletons before allocating a new world.
        if (world != null) world.Clear();
        world = new BoxWorld(width, height, depth);
        
        enemyEntityIds.Clear();
        enemies.Clear();
        projectileEntityIds.Clear();
        projectiles.Clear();
        activePowerups.Clear();

        world.CreatePlayer(cachedPlayerStart);
        
        List<int> generatedPowerupIds;
        List<int> enemyIds = world.GenerateLevel(cachedLevelData, tileSize, new Vector3(0, 0, constantZPosition), out generatedPowerupIds);
        
        foreach (int pId in generatedPowerupIds)
        {
            // FIX: Safely retrieve the position rather than assuming Matrix Index == Entity ID
            if (world.TryGetEntity(pId, out BoxEntity pEntity))
            {
                Vector3 actualPos = pEntity.Position;
                PowerupType matchedType = PowerupType.Fireball; 
                float minDistance = float.MaxValue;

                foreach (var kvp in cachedPowerupsMap)
                {
                    float dist = Vector3.Distance(actualPos, kvp.Key);
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        matchedType = kvp.Value;
                    }
                }
                activePowerups[pId] = matchedType;
            }
        }
        
        foreach (int id in enemyIds)
        {
            enemyEntityIds.Add(id);
            enemies.Add(new EnemyController(world, id, enemySpeed));
        }

        player = new PlayerController(world, cameraFollow, cachedPlayerStart, movementSpeed, gravity, fallGravityMultiplier, jumpForce, coyoteTime, jumpBufferTime);

        // Link the timer to the player's death sequence
        if (gameplayManager != null)
        {
            gameplayManager.onTimeOut.RemoveAllListeners();
            gameplayManager.onTimeOut.AddListener(() => 
            {
                if (!player.isDead && !player.hasWon) 
                    player.Die();
            });
        }

        player.OnDie = () => 
        {
            if (gameplayManager != null)
            {
                gameplayManager.LoseLife();
                if (gameplayManager.GetCurrentLives() > 0) SetupLevel(); 
                else player.isDead = true; 
            }
            else SetupLevel(); 
        };

        player.OnPowerupCollected = (powerupId) =>
        {
            if (activePowerups.TryGetValue(powerupId, out PowerupType type))
            {
                activePowerups.Remove(powerupId);
                switch (type)
                {
                    case PowerupType.Life:
                        if (gameplayManager != null) gameplayManager.AddLife();
                        break;
                    case PowerupType.Fireball:
                        player.hasFirePower = true;
                        break;
                    case PowerupType.Invincible:
                        player.SetInvincible(invincibilityDuration);
                        break;
                }
            }
        };

        player.OnWin = () => { if (gameplayManager != null) gameplayManager.WinGame(); };

        player.OnShoot = (spawnPos, direction) =>
        {
            if (projectiles.Count < maxFireballs) 
            {
                Vector3 adjustedSpawnPos = spawnPos + new Vector3(fireballSpawnOffset.x * Mathf.Sign(direction), fireballSpawnOffset.y, fireballSpawnOffset.z);
                int projId = world.SpawnProjectile(spawnPos);
                projectileEntityIds.Add(projId); 
                
                world.SetRotation(projId, new Vector3(0, 0, -direction * fireballRotationSpeed)); 
                projectiles.Add(new FireballController(world, projId, adjustedSpawnPos, direction, fireballSpeed, fireballGravity, fireballBounceForce));
            }
        };
    }

    private bool TryGetCulledMatrix(Matrix4x4 originalMatrix, Vector3 camPos, Vector3 camForward, out Matrix4x4 result)
    {
        Vector3 pos = originalMatrix.GetColumn(3);
        Vector3 dir = pos - camPos;
        float dist = dir.magnitude;
        
        float scaleMultiplier = 1f;

        if (dist > 0.1f)
        {
            dir /= dist;
            float dot = Vector3.Dot(camForward, dir);

            // 1. Cull if outside camera view (dot product)
            // 2. Cull if past max distance
            if (dot < dotProductThreshold || dist > fadeEndDistance)
            {
                scaleMultiplier = 0f;
            }
            // 3. Scale down proportionally if in the fade zone
            else if (dist > fadeStartDistance)
            {
                scaleMultiplier = 1f - ((dist - fadeStartDistance) / (fadeEndDistance - fadeStartDistance));
            }
        }

        // Save performance by entirely skipping rendering for invisible meshes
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

        // Apply new scale to the matrix
        Quaternion rot = originalMatrix.rotation;
        Vector3 scale = originalMatrix.lossyScale * scaleMultiplier;
        result = Matrix4x4.TRS(pos, rot, scale);
        return true;
    }

    void Update()
    {
        if (player == null || world == null) return; 

        player.Tick(Time.deltaTime);
        if (player.hasWon) return;
        
        foreach (var enemy in enemies) enemy.Tick(Time.deltaTime);

        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            if (!projectiles[i].Tick(Time.deltaTime)) projectiles.RemoveAt(i);
        }

        world.Tick(Time.deltaTime, Time.unscaledTime);
        CollisionManager.Instance.PerformCollisionChecks();
        
        List<Matrix4x4> worldMatrices = world.Matrices;
        
        List<Matrix4x4> blockMats = new List<Matrix4x4>();
        List<Matrix4x4> playerMats = new List<Matrix4x4>();
        List<Matrix4x4> playerInvincMats = new List<Matrix4x4>();
        List<Matrix4x4> playerFireMats = new List<Matrix4x4>();
        List<Matrix4x4> enemyMats = new List<Matrix4x4>();
        List<Matrix4x4> flagMats = new List<Matrix4x4>();
        List<Matrix4x4> projectileMats = new List<Matrix4x4>();
        List<Matrix4x4> puFireballMats = new List<Matrix4x4>();
        List<Matrix4x4> puLifeMats = new List<Matrix4x4>();
        List<Matrix4x4> puInvincMats = new List<Matrix4x4>();

        bool[] matrixClaimed = new bool[worldMatrices.Count];
        
        // Grab camera positional data for the frame
        Vector3 camPos = cameraFollow.transform.position;
        Vector3 camForward = cameraFollow.transform.forward;

        System.Action<int, List<Matrix4x4>> ClaimMatrix = (entityId, targetList) => 
        {
            if (world.TryGetEntity(entityId, out BoxEntity e)) 
            {
                if (e.MatrixIndex < worldMatrices.Count) 
                {
                    // Apply dot product culling and distance scaling
                    if (TryGetCulledMatrix(worldMatrices[e.MatrixIndex], camPos, camForward, out Matrix4x4 culledMat))
                    {
                        targetList.Add(culledMat);
                    }
                    
                    // Claim it so it doesn't render twice, even if it was fully culled
                    matrixClaimed[e.MatrixIndex] = true; 
                }
            }
        };

        // Player
        var activePlayerList = player.IsInvincible ? playerInvincMats : (player.hasFirePower ? playerFireMats : playerMats);
        ClaimMatrix(world.PlayerId, activePlayerList);
        
        // Flag
        ClaimMatrix(world.FlagId, flagMats);
        
        // Enemies & Projectiles
        foreach (int eId in enemyEntityIds) ClaimMatrix(eId, enemyMats);
        foreach (int projId in projectileEntityIds) ClaimMatrix(projId, projectileMats);

        // Powerups
        foreach (var kvp in activePowerups)
        {
            var targetList = kvp.Value == PowerupType.Fireball ? puFireballMats :
                             (kvp.Value == PowerupType.Life ? puLifeMats : puInvincMats);
            ClaimMatrix(kvp.Key, targetList);
        }

        // Everything unclaimed is an environment block
        for (int i = 0; i < worldMatrices.Count; i++)
        {
            if (!matrixClaimed[i])
            {
                if (TryGetCulledMatrix(worldMatrices[i], camPos, camForward, out Matrix4x4 culledMat))
                {
                    blockMats.Add(culledMat);
                }
            }
        }
        
        // Spike arrays are separate from world matrices, so we process them here
        List<Matrix4x4> culledSpikeMats = new List<Matrix4x4>();
        for (int i = 0; i < spikeMatrices.Count; i++)
        {
            if (TryGetCulledMatrix(spikeMatrices[i], camPos, camForward, out Matrix4x4 culledMat))
            {
                culledSpikeMats.Add(culledMat);
            }
        }

        if (blockMats.Count > 0) blockRenderer.Render(blockMats);
        if (playerMats.Count > 0) playerRenderer.Render(playerMats);
        if (playerInvincMats.Count > 0) playerInvincibleRenderer.Render(playerInvincMats);
        if (playerFireMats.Count > 0) playerFireRenderer.Render(playerFireMats);
        if (enemyMats.Count > 0) enemyRenderer.Render(enemyMats);
        if (flagMats.Count > 0) flagRenderer.Render(flagMats);
        if (projectileMats.Count > 0) projectileRenderer.Render(projectileMats);
        if (puFireballMats.Count > 0) puFireballRenderer.Render(puFireballMats);
        if (puLifeMats.Count > 0) puLifeRenderer.Render(puLifeMats);
        if (puInvincMats.Count > 0) puInvincibleRenderer.Render(puInvincMats);
        
        if (culledSpikeMats.Count > 0) spikeRenderer.Render(culledSpikeMats);
    }

    private Material CreateColoredMaterial(Color color)
    {
        Material mat = new Material(material);
        mat.color = color;
        mat.enableInstancing = true; 
        return mat;
    }

    private int[,] ParseTextureToLevelData(Texture2D tex, float currentTileSize, out Vector3 spawnPos, out Dictionary<Vector3, PowerupType> parsedPowerupsMap)
    {
        int w = tex.width;
        int h = tex.height;
        int[,] mapData = new int[h, w];
        parsedPowerupsMap = new Dictionary<Vector3, PowerupType>();
    
        spawnPos = new Vector3(2 * currentTileSize, 10 * currentTileSize, constantZPosition);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color pixelColor = tex.GetPixel(x, y);
                int arrayY = (h - 1) - y;

                if (pixelColor.a < 0.1f || IsColorMatch(pixelColor, airColor)) mapData[arrayY, x] = 0; 
                else if (IsColorMatch(pixelColor, blockColor)) mapData[arrayY, x] = 1;
                else if (IsColorMatch(pixelColor, enemyColor)) mapData[arrayY, x] = 2;
                else if (IsColorMatch(pixelColor, spikeColor)) mapData[arrayY, x] = 4;
                else if (IsColorMatch(pixelColor, flagColor))  mapData[arrayY, x] = 5;
                else if (IsColorMatch(pixelColor, playerSpawnColor))
                {
                    mapData[arrayY, x] = 0; 
                    float worldY = (h - arrayY) * currentTileSize;
                    spawnPos = new Vector3(x * currentTileSize, worldY, constantZPosition);
                }
                else if (IsColorMatch(pixelColor, powerupFireballMapColor)) 
                { 
                    mapData[arrayY, x] = 3; 
                    float worldY = (h - arrayY) * currentTileSize;
                    parsedPowerupsMap[new Vector3(x * currentTileSize, worldY, constantZPosition)] = PowerupType.Fireball;
                }
                else if (IsColorMatch(pixelColor, powerupLifeMapColor)) 
                { 
                    mapData[arrayY, x] = 3; 
                    float worldY = (h - arrayY) * currentTileSize;
                    parsedPowerupsMap[new Vector3(x * currentTileSize, worldY, constantZPosition)] = PowerupType.Life;
                }
                else if (IsColorMatch(pixelColor, powerupInvincibleMapColor)) 
                { 
                    mapData[arrayY, x] = 3; 
                    float worldY = (h - arrayY) * currentTileSize;
                    parsedPowerupsMap[new Vector3(x * currentTileSize, worldY, constantZPosition)] = PowerupType.Invincible;
                }
            }
        }

        return mapData;
    }

    private bool IsColorMatch(Color c1, Color c2)
    {
        return Mathf.Abs(c1.r - c2.r) <= colorTolerance && Mathf.Abs(c1.g - c2.g) <= colorTolerance && Mathf.Abs(c1.b - c2.b) <= colorTolerance;
    }

    private void SetupCamera()
    {
        if (cameraFollow != null) return;
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraFollow = mainCamera.GetComponent<PlayerCameraFollow>();
            if (cameraFollow == null) cameraFollow = mainCamera.gameObject.AddComponent<PlayerCameraFollow>();
        }
        else
        {
            GameObject cameraObj = new GameObject("PlayerCamera");
            Camera cam = cameraObj.AddComponent<Camera>();
            cameraFollow = cameraObj.AddComponent<PlayerCameraFollow>();
            cam.tag = "MainCamera";
        }
        cameraFollow.offset = new Vector3(0, 0, -15);
        cameraFollow.smoothSpeed = 0.1f;
    }
}