using Core;
using UnityEngine;

namespace Gameplay
{
    public class EnemyController
    {
        private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;
        private const float SensorOffset = 0.1f;
        private const float SensorHalfExtent = 0.05f;

        private readonly BoxWorld _world;
        private readonly int _entityId;
        private readonly float _speed;

        private int _direction = -1; // -1 for left, 1 for right

        public EnemyController(BoxWorld world, int entityId, float speed)
        {
            _world = world;
            _entityId = entityId;
            _speed = speed;
        }

        public void Tick(float deltaTime)
        {
            if (!_world.TryGetEntity(_entityId, out BoxEntity entity)) return;

            Vector3 currentPos = entity.Position;
            Vector3 proposedPos = currentPos;
            proposedPos.x += _direction * _speed * deltaTime;

            bool hitWall = CollisionManager.Instance.CheckCollision(_entityId, proposedPos, SolidLayers);
            bool isLedge = false;

            if (!hitWall)
            {
                Vector3 center = proposedPos + entity.Collider.offset;
                Vector3 extents = entity.Collider.HalfSize;

                Vector3 sensorCenter = center + new Vector3(_direction * (extents.x + SensorOffset), -extents.y - SensorOffset, 0f);
                Vector3 sensorHalfSize = new Vector3(SensorHalfExtent, SensorHalfExtent, extents.z);

                isLedge = !CollisionManager.Instance.OverlapBox(sensorCenter, sensorHalfSize, SolidLayers);
            }

            if (hitWall || isLedge)
            {
                _direction *= -1;
                proposedPos = currentPos;
                proposedPos.x += _direction * _speed * deltaTime;
            }

            _world.MoveEntity(_entityId, proposedPos);
        }
    }
}