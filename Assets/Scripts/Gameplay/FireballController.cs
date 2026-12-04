using System.Collections.Generic;
using Core;
using UnityEngine;

namespace Gameplay
{
    public class FireballController
    {
        private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;
        private const float KillPlaneY = -100f;

        public int EntityId { get; }

        private readonly BoxWorld _world;
        private readonly float _gravity;
        private readonly float _bounceForce;
        private readonly List<CustomCollider> _hitBuffer = new List<CustomCollider>(4);

        private Vector3 _position;
        private Vector3 _velocity;
        private bool _isDead;

        public FireballController(BoxWorld world, int entityId, Vector3 startPos, int direction, float speed, float gravity, float bounceForce)
        {
            _world = world;
            EntityId = entityId;
            _position = startPos;
            _gravity = gravity;
            _bounceForce = bounceForce;
            _velocity = new Vector3(direction * speed, -gravity * 0.1f, 0f);
        }

        public bool Tick(float deltaTime)
        {
            if (_isDead || !_world.TryGetEntity(EntityId, out _)) return false;

            _velocity.y -= _gravity * deltaTime;

            // Horizontal movement
            Vector3 targetX = _position;
            targetX.x += _velocity.x * deltaTime;
            if (CollisionManager.Instance.CheckCollision(EntityId, targetX, SolidLayers))
            {
                Die();
                return false;
            }
            _position.x = targetX.x;

            // Vertical movement
            Vector3 targetY = _position;
            targetY.y += _velocity.y * deltaTime;
            if (CollisionManager.Instance.CheckCollision(EntityId, targetY, SolidLayers))
            {
                _velocity.y = _velocity.y < 0f ? _bounceForce : -_velocity.y;
            }
            else
            {
                _position.y = targetY.y;
            }

            // Enemy hit check
            if (CollisionManager.Instance.CheckCollision(EntityId, _position, _hitBuffer, CollisionLayerMask.Enemy))
            {
                _world.RemoveEntity(_hitBuffer[0].ID);
                Die();
                return false;
            }

            if (_position.y < KillPlaneY)
            {
                Die();
                return false;
            }

            _world.MoveEntity(EntityId, _position);
            return true;
        }

        private void Die()
        {
            _isDead = true;
            _world.RemoveEntity(EntityId);
        }
    }
}