using System.Collections.Generic;
using UnityEngine;

namespace Core
{
    public enum TileType
    {
        Air = 0,
        Block = 1,
        Enemy = 2,
        Powerup = 3,
        Spike = 4,
        Flag = 5
    }

    public class BoxEntity
    {
        public int Id;
        public int MatrixIndex;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 BaseScale;
        public Vector3 CurrentScale;
        public CustomCollider Collider;
        public bool IsHiddenFromDefaultRender;

        public Vector3? RotationSpeed;
        public ScalePulseSettings? PulseSettings;
    }

    public readonly struct ScalePulseSettings
    {
        public readonly Vector3 MinScale;
        public readonly Vector3 MaxScale;
        public readonly float Speed;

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
        public int FlagId { get; private set; } = -1;
        public CustomCollider PlayerCollider { get; private set; }

        private readonly List<BoxEntity> _entities = new List<BoxEntity>();
        private readonly Dictionary<int, BoxEntity> _entitiesById = new Dictionary<int, BoxEntity>();

        private readonly float _width;
        private readonly float _height;
        private readonly float _depth;
        private BoxEntity _playerEntity;

        public BoxWorld(float width, float height, float depth)
        {
            _width = width;
            _height = height;
            _depth = depth;
        }

        public void Tick(float deltaTime, float unscaledTime)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                BoxEntity entity = _entities[i];
                bool dirty = false;

                if (entity.RotationSpeed.HasValue)
                {
                    entity.Rotation *= Quaternion.Euler(entity.RotationSpeed.Value * deltaTime);
                    dirty = true;
                }

                if (entity.PulseSettings.HasValue)
                {
                    ScalePulseSettings pulse = entity.PulseSettings.Value;
                    float t = (Mathf.Sin(unscaledTime * pulse.Speed) + 1f) * 0.5f;
                    entity.CurrentScale = Vector3.Scale(entity.BaseScale, Vector3.Lerp(pulse.MinScale, pulse.MaxScale, t));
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
            )
            {
                offset = size * 0.5f
            };

            _playerEntity = AddBox(position, Quaternion.identity, Vector3.one, PlayerCollider);
            PlayerId = _playerEntity.Id;
        }

        public void GenerateLevel(TileType[,] levelData, float tileSize, Vector3 offset, List<int> outEnemyIds, List<int> outPowerupIds)
        {
            outEnemyIds.Clear();
            outPowerupIds.Clear();

            int rows = levelData.GetLength(0);
            int cols = levelData.GetLength(1);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    TileType tile = levelData[y, x];
                    if (tile == TileType.Air) continue;

                    Vector3 position = new Vector3(x * tileSize, (rows - y) * tileSize, 0f) + offset;

                    switch (tile)
                    {
                        case TileType.Block:
                            AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Environment);
                            break;

                        case TileType.Enemy:
                            outEnemyIds.Add(AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Enemy));
                            break;

                        case TileType.Powerup:
                            outPowerupIds.Add(AddLevelEntity(position, Vector3.one * tileSize, CollisionLayer.Pickup));
                            break;

                        case TileType.Spike:
                            Vector3 spikeScale = Vector3.one * (tileSize * 0.4f);
                            Vector3 spikePos = position - new Vector3(0f, tileSize * 0.3f, 0f);
                            // Rendered separately via pyramid mesh, so hide its cube matrix
                            AddLevelEntity(spikePos, spikeScale, CollisionLayer.DeathZone, hideDefaultMesh: true);
                            break;

                        case TileType.Flag:
                            Vector3 flagScale = new Vector3(tileSize * 0.2f, tileSize * 2f, tileSize * 0.2f);
                            FlagId = AddLevelEntity(position, flagScale, CollisionLayer.Pickup);
                            SetScalePulser(FlagId, Vector3.one, new Vector3(1.2f, 1f, 1.2f), 3f);
                            break;
                    }
                }
            }
        }

        private int AddLevelEntity(Vector3 position, Vector3 scale, CollisionLayer layer, bool hideDefaultMesh = false)
        {
            Vector3 size = ScaledSize(scale);
            var collider = new CustomCollider(position, size, layer)
            {
                offset = size * 0.5f
            };

            BoxEntity entity = AddBox(position, Quaternion.identity, scale, collider, hideDefaultMesh);
            return entity.Id;
        }

        public int SpawnProjectile(Vector3 position)
        {
            Vector3 scale = Vector3.one * 0.4f;
            Vector3 size = ScaledSize(scale);
            var collider = new CustomCollider(position, size, CollisionLayer.Projectile)
            {
                offset = size * 0.5f
            };

            return AddBox(position, Quaternion.identity, scale, collider).Id;
        }

        public void SetRotation(int id, Vector3 rotationSpeed)
        {
            if (_entitiesById.TryGetValue(id, out BoxEntity entity))
                entity.RotationSpeed = rotationSpeed;
        }

        public void SetScalePulser(int id, Vector3 minScale, Vector3 maxScale, float speed = 5f)
        {
            if (_entitiesById.TryGetValue(id, out BoxEntity entity))
                entity.PulseSettings = new ScalePulseSettings(minScale, maxScale, speed);
        }

        public bool TryGetEntity(int id, out BoxEntity entity) =>
            _entitiesById.TryGetValue(id, out entity);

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

        public void RemoveEntity(int id)
        {
            if (_entitiesById.TryGetValue(id, out BoxEntity entity))
            {
                CollisionManager.Instance.UnregisterCollider(id);
                _entitiesById.Remove(id);
                _entities.Remove(entity);

                if (entity.MatrixIndex >= 0 && entity.MatrixIndex < Matrices.Count)
                    Matrices[entity.MatrixIndex] = Matrix4x4.Scale(Vector3.zero);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _entities.Count; i++)
                CollisionManager.Instance.UnregisterCollider(_entities[i].Id);

            _entities.Clear();
            _entitiesById.Clear();
            Matrices.Clear();

            _playerEntity = null;
            PlayerId = -1;
            FlagId = -1;
        }

        private Vector3 ScaledSize(Vector3 scale) =>
            new Vector3(_width * scale.x, _height * scale.y, _depth * scale.z);

        private BoxEntity AddBox(Vector3 position, Quaternion rotation, Vector3 scale, CustomCollider collider, bool hideDefaultMesh = false)
        {
            int id = CollisionManager.Instance.RegisterCollider(collider);
            Matrix4x4 matrix = hideDefaultMesh ? Matrix4x4.Scale(Vector3.zero) : Matrix4x4.TRS(position, rotation, scale);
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
                Collider = collider,
                IsHiddenFromDefaultRender = hideDefaultMesh
            };

            _entities.Add(entity);
            _entitiesById[id] = entity;
            return entity;
        }

        private void SyncEntity(BoxEntity entity)
        {
            if (entity.MatrixIndex < 0 || entity.MatrixIndex >= Matrices.Count) return;

            Matrix4x4 matrix = entity.IsHiddenFromDefaultRender
                ? Matrix4x4.Scale(Vector3.zero)
                : Matrix4x4.TRS(entity.Position, entity.Rotation, entity.CurrentScale);

            Matrices[entity.MatrixIndex] = matrix;

            Vector3 scaledSize = ScaledSize(entity.CurrentScale);
            entity.Collider.offset = scaledSize * 0.5f;
            CollisionManager.Instance.UpdateCollider(entity.Id, entity.Position, scaledSize);
            CollisionManager.Instance.UpdateMatrix(entity.Id, matrix);
        }
    }
}