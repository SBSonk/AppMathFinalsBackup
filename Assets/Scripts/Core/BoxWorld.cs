using System.Collections.Generic;
using Core;
using UnityEngine;

public class BoxEntity
{
    public int Id;
    public int MatrixIndex;
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 BaseScale;
    public Vector3 CurrentScale;
    public CustomCollider Collider;

    public Vector3? RotationSpeed;
    public ScalePulseSettings? PulseSettings;
}

public struct ScalePulseSettings
{
    public Vector3 MinScale;
    public Vector3 MaxScale;
    public float Speed;

    public ScalePulseSettings(Vector3 minScale, Vector3 maxScale, float speed = 5f)
    {
        MinScale = minScale;
        MaxScale = maxScale;
        Speed = speed;
    }
}

public class BoxWorld
{
    public List<Matrix4x4> Matrices { get; } = new List<Matrix4x4>();
    public int PlayerId { get; private set; } = -1;
    public CustomCollider PlayerCollider { get; private set; }
    
    public int FlagId { get; private set; } = -1;

    private readonly List<BoxEntity> _entities = new List<BoxEntity>();
    private readonly Dictionary<int, BoxEntity> _entitiesById = new Dictionary<int, BoxEntity>();

    private readonly float width;
    private readonly float height;
    private readonly float depth;
    private BoxEntity _playerEntity;

    public BoxWorld(float width, float height, float depth)
    {
        this.width = width;
        this.height = height;
        this.depth = depth;
    }

    public void Tick(float deltaTime, float unscaledTime)
    {
        for (int i = 0; i < _entities.Count; i++)
        {
            BoxEntity entity = _entities[i];
            bool dirty = false;

            if (entity.RotationSpeed.HasValue)
            {
                Vector3 deltaRot = entity.RotationSpeed.Value * deltaTime;
                entity.Rotation *= Quaternion.Euler(deltaRot);
                dirty = true;
            }

            if (entity.PulseSettings.HasValue)
            {
                ScalePulseSettings pulse = entity.PulseSettings.Value;
                float t = (Mathf.Sin(unscaledTime * pulse.Speed) + 1f) * 0.5f;
                Vector3 multiplier = Vector3.Lerp(pulse.MinScale, pulse.MaxScale, t);
                entity.CurrentScale = Vector3.Scale(entity.BaseScale, multiplier);
                dirty = true;
            }

            if (dirty)
            {
                SyncEntity(entity);
            }
        }
    }

    public void CreatePlayer(Vector3 position)
    {
        Vector3 size = ScaledSize(Vector3.one);
        PlayerCollider = new CustomCollider(
            position,
            size,
            CollisionLayer.Player,
            CollisionLayerMask.Pickup | CollisionLayerMask.DeathZone | CollisionLayerMask.Enemy
        );
        PlayerCollider.offset = size * 0.5f;

        _playerEntity = AddBox(position, Quaternion.identity, Vector3.one, PlayerCollider);
        PlayerId = _playerEntity.Id;
    }

    public void CreateGround(Vector3 position, float groundWidth, float groundDepth)
    {
        Vector3 scale = new Vector3(groundWidth, 1f, groundDepth);
        Vector3 size = ScaledSize(scale);

        var collider = new CustomCollider(position, size, CollisionLayer.Environment)
        {
            offset = size * 0.5f
        };

        AddBox(position, Quaternion.identity, scale, collider);
    }

    public void SpawnRandomBoxes(int count, Vector2 xRange, Vector2 yRange, float z)
    {
        for (int i = 0; i < count; i++)
        {
            AddRandomBox(xRange, yRange, z);
        }
    }

    public BoxEntity AddRandomBox(Vector2 xRange, Vector2 yRange, float z)
    {
        Vector3 position = new Vector3(Random.Range(xRange.x, xRange.y), Random.Range(yRange.x, yRange.y), z);
        Quaternion rotation = Quaternion.identity;
        Vector3 scale = new Vector3(Random.Range(0.5f, 3f), Random.Range(0.5f, 3f), Random.Range(0.5f, 3f));
        Vector3 size = ScaledSize(scale);

        var collider = new CustomCollider(position, size, CollisionLayer.Obstacle)
        {
            offset = size * 0.5f
        };

        return AddBox(position, rotation, scale, collider);
    }

    public List<int> GenerateLevel(int[,] levelData, float tileSize, Vector3 offset, out List<int> powerupIds)
    {
        List<int> enemyIds = new List<int>();
        powerupIds = new List<int>(); 

        for (int y = 0; y < levelData.GetLength(0); y++)
        {
            for (int x = 0; x < levelData.GetLength(1); x++)
            {
                int tileType = levelData[y, x];
                if (tileType == 0) continue;

                Vector3 position = new Vector3(x * tileSize, (levelData.GetLength(0) - y) * tileSize, 0) + offset;
                
                switch (tileType)
                {
                    case 1: 
                        AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Environment);
                        break;
                    case 2: 
                        enemyIds.Add(AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Enemy));
                        break;
                    case 3: 
                        powerupIds.Add(AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Pickup));
                        break;
                    case 4: 
                        Vector3 spikeScale = new Vector3(tileSize * 0.4f, tileSize * 0.4f, tileSize * 0.4f);
                        Vector3 spikePos = position - new Vector3(0, tileSize * 0.3f, 0); 
                        AddLevelEntity(spikePos, spikeScale, CollisionLayer.DeathZone);
                        break;
                    case 5: 
                        Vector3 flagScale = new Vector3(tileSize * 0.2f, tileSize * 2f, tileSize * 0.2f);
                        FlagId = AddLevelEntity(position, flagScale, CollisionLayer.Pickup); 
                        SetScalePulser(FlagId, Vector3.one, new Vector3(1.2f, 1f, 1.2f), 3f);
                        break;
                }
            }
        }
        return enemyIds;
    }

    private int AddLevelEntity(Vector3 position, Vector3 scale, CollisionLayer layer)
    {
        Vector3 size = ScaledSize(scale);
        var collider = new CustomCollider(position, size, layer)
        {
            offset = size * 0.5f 
        };

        BoxEntity entity = AddBox(position, Quaternion.identity, scale, collider);
        return entity.Id;
    }

    public void SetRotation(int id, Vector3 rotationSpeed)
    {
        if (_entitiesById.TryGetValue(id, out BoxEntity entity))
        {
            entity.RotationSpeed = rotationSpeed;
        }
    }

    public void SetScalePulser(int id, Vector3 minScale, Vector3 maxScale, float speed = 5f)
    {
        if (_entitiesById.TryGetValue(id, out BoxEntity entity))
        {
            entity.PulseSettings = new ScalePulseSettings(minScale, maxScale, speed);
        }
    }

    public bool TryGetEntity(int id, out BoxEntity entity)
    {
        return _entitiesById.TryGetValue(id, out entity);
    }

    public void MovePlayer(Vector3 position)
    {
        if (_playerEntity == null) return;

        _playerEntity.Position = position;
        SyncEntity(_playerEntity);
    }

    public void MoveEntity(int id, Vector3 newPosition)
    {
        if (_entitiesById.TryGetValue(id, out BoxEntity entity))
        {
            entity.Position = newPosition;
            SyncEntity(entity);
        }
    }

    private Vector3 ScaledSize(Vector3 scale) => new Vector3(width * scale.x, height * scale.y, depth * scale.z);

    private BoxEntity AddBox(Vector3 position, Quaternion rotation, Vector3 scale, CustomCollider collider)
    {
        int id = CollisionManager.Instance.RegisterCollider(collider);
        Matrix4x4 matrix = Matrix4x4.TRS(position, rotation, scale);
        int matrixIndex = Matrices.Count;
        Matrices.Add(matrix);
        CollisionManager.Instance.UpdateMatrix(id, matrix);

        var entity = new BoxEntity
        {
            Id = id,
            MatrixIndex = matrixIndex,
            Position = position,
            Rotation = rotation,
            BaseScale = scale,
            CurrentScale = scale,
            Collider = collider
        };

        _entities.Add(entity);
        _entitiesById[id] = entity;
        return entity;
    }

    public void RemoveEntity(int id)
    {
        if (_entitiesById.TryGetValue(id, out BoxEntity entity))
        {
            CollisionManager.Instance.UnregisterCollider(id);
            _entitiesById.Remove(id);
            _entities.Remove(entity);
            
            Matrices[entity.MatrixIndex] = Matrix4x4.Scale(Vector3.zero);
        }
    }    
    
    // NEW: Clears physics and matrix references on level reset
    // NEW: Clears physics and matrix references on level reset
    public void Clear()
    {
        for (int i = 0; i < _entities.Count; i++)
        {
            CollisionManager.Instance.UnregisterCollider(_entities[i].Id);
        }
        _entities.Clear();
        _entitiesById.Clear();
        Matrices.Clear();
        
        // Nullify references so leftover method calls in the same frame don't try to sync
        _playerEntity = null;
        PlayerId = -1;
        FlagId = -1;
    }
    
    private void SyncEntity(BoxEntity entity)
    {
        // Safety check to prevent Out of Range exceptions if called during a frame teardown
        if (entity.MatrixIndex < 0 || entity.MatrixIndex >= Matrices.Count) return;

        Matrix4x4 matrix = Matrix4x4.TRS(entity.Position, entity.Rotation, entity.CurrentScale);
        Matrices[entity.MatrixIndex] = matrix;

        Vector3 scaledSize = ScaledSize(entity.CurrentScale);
        entity.Collider.offset = scaledSize * 0.5f;
        CollisionManager.Instance.UpdateCollider(entity.Id, entity.Position, scaledSize);
        CollisionManager.Instance.UpdateMatrix(entity.Id, matrix);
    }
    
    public int SpawnProjectile(Vector3 position)
    {
        Vector3 scale = Vector3.one * 0.4f; 
        Vector3 size = ScaledSize(scale);
        var collider = new CustomCollider(position, size, CollisionLayer.Projectile)
        {
            offset = size * 0.5f 
        };

        BoxEntity entity = AddBox(position, Quaternion.identity, scale, collider);
        return entity.Id;
    }
}