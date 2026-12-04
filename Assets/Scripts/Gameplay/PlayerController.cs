using System;
using System.Collections.Generic;
using Core;
using UnityEngine;

namespace Gameplay
{
    public class PlayerController
    {
        private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;
        private const CollisionLayerMask TriggerLayers = CollisionLayerMask.Enemy | CollisionLayerMask.Pickup | CollisionLayerMask.DeathZone;
        private const float GroundCheckDistance = 0.05f;
        private const float AirSpeedMultiplier = 0.5f;
        private const float StompVerticalThreshold = 0.2f;

        private readonly BoxWorld _world;
        private readonly PlayerCameraFollow _cameraFollow;
        private readonly float _speed;
        private readonly float _gravity;
        private readonly float _fallGravityMultiplier;
        private readonly float _jumpForce;
        private readonly float _coyoteTimeDuration;
        private readonly float _jumpBufferTimeDuration;
        private readonly List<CustomCollider> _triggerHits = new List<CustomCollider>(8);

        private Vector3 _position;
        private Vector3 _velocity;
        private Vector3 _spawnPosition;
        private bool _isGrounded;

        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _invincibilityTimer;
        private int _facingDirection = 1;

        public bool HasFirePower { get; set; }
        public bool HasWon { get; private set; }
        public bool IsDead { get; set; }
        public bool IsInvincible => _invincibilityTimer > 0f;

        public event Action<Vector3, int> OnShoot;
        public event Action OnDie;
        public event Action OnWin;
        public event Action<int> OnPowerupCollected;

        public PlayerController(
            BoxWorld world,
            PlayerCameraFollow cameraFollow,
            Vector3 startPosition,
            float speed,
            float gravity,
            float fallGravityMultiplier = 0.5f,
            float jumpForce = 15f,
            float coyoteTime = 0.2f,
            float jumpBufferTime = 0.2f)
        {
            _world = world;
            _cameraFollow = cameraFollow;
            _speed = speed;
            _gravity = gravity;
            _fallGravityMultiplier = fallGravityMultiplier;
            _jumpForce = jumpForce;
            _coyoteTimeDuration = coyoteTime;
            _jumpBufferTimeDuration = jumpBufferTime;

            _position = startPosition;
            _spawnPosition = startPosition;
        }

        public void Tick(float deltaTime)
        {
            if (HasWon || IsDead) return;

            if (_invincibilityTimer > 0f)
                _invincibilityTimer -= deltaTime;

            UpdateTimers(deltaTime);
            HandleJump();
            HandleShooting();
            ApplyGravity(deltaTime);
            MoveHorizontal(deltaTime);
            MoveVertical(deltaTime);
            CheckTriggers();

            _world.MovePlayer(_position);
            _cameraFollow?.SetPlayerPosition(_position);
        }

        public void SetInvincible(float duration) => _invincibilityTimer = duration;

        public void Die() => OnDie?.Invoke();

        public void Respawn()
        {
            _position = _spawnPosition;
            _velocity = Vector3.zero;
            _isGrounded = false;
            HasFirePower = false;
            IsDead = false;
            _invincibilityTimer = 0f;

            _world.MovePlayer(_position);
            _cameraFollow?.SetPlayerPosition(_position);
        }

        private void HandleShooting()
        {
            if (HasFirePower && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
            {
                Vector3 spawnPos = _position + new Vector3(_facingDirection * 0.5f, 0.5f, 0f);
                OnShoot?.Invoke(spawnPos, _facingDirection);
            }
        }

        private void CheckTriggers()
        {
            if (!CollisionManager.Instance.CheckCollision(_world.PlayerId, _position, _triggerHits, TriggerLayers))
                return;

            for (int i = 0; i < _triggerHits.Count; i++)
            {
                CustomCollider hit = _triggerHits[i];

                switch (hit.layer)
                {
                    case CollisionLayer.DeathZone:
                        if (!IsInvincible)
                        {
                            Die();
                            return;
                        }
                        break;

                    case CollisionLayer.Pickup:
                        if (hit.ID == _world.FlagId)
                        {
                            HasWon = true;
                            OnWin?.Invoke();
                            return;
                        }
                        OnPowerupCollected?.Invoke(hit.ID);
                        _world.RemoveEntity(hit.ID);
                        break;

                    case CollisionLayer.Enemy:
                        if (IsInvincible)
                        {
                            _world.RemoveEntity(hit.ID);
                        }
                        else if (_velocity.y < 0f && _position.y > hit.Position.y - StompVerticalThreshold)
                        {
                            _velocity.y = _jumpForce;
                            _world.RemoveEntity(hit.ID);
                        }
                        else
                        {
                            Die();
                            return;
                        }
                        break;
                }
            }
        }

        private void UpdateTimers(float deltaTime)
        {
            bool actuallyGrounded = _velocity.y <= 0f && IsBlocked(_position + Vector3.down * GroundCheckDistance);

            if (actuallyGrounded)
            {
                _coyoteTimer = _coyoteTimeDuration;
                _isGrounded = true;
            }
            else
            {
                _coyoteTimer -= deltaTime;
                _isGrounded = false;
            }

            if (Input.GetKeyDown(KeyCode.Space))
                _jumpBufferTimer = _jumpBufferTimeDuration;
            else
                _jumpBufferTimer -= deltaTime;
        }

        private void HandleJump()
        {
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                _velocity.y = _jumpForce;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                _isGrounded = false;
            }
        }

        private void ApplyGravity(float deltaTime)
        {
            if (!_isGrounded)
            {
                float activeGravity = _velocity.y < 0f ? _gravity * _fallGravityMultiplier : _gravity;
                _velocity.y -= activeGravity * deltaTime;
            }
            else if (_velocity.y < 0f)
            {
                _velocity.y = 0f;
            }
        }

        private void MoveHorizontal(float deltaTime)
        {
            float input = 0f;
            if (Input.GetKey(KeyCode.A)) input -= 1f;
            if (Input.GetKey(KeyCode.D)) input += 1f;

            if (!Mathf.Approximately(input, 0f))
                _facingDirection = input > 0f ? 1 : -1;

            float currentSpeed = _isGrounded ? _speed : _speed * AirSpeedMultiplier;

            Vector3 target = _position;
            target.x += input * currentSpeed * deltaTime;

            if (!IsBlocked(target))
                _position.x = target.x;
        }

        private void MoveVertical(float deltaTime)
        {
            if (Mathf.Approximately(_velocity.y, 0f)) return;

            Vector3 target = _position;
            target.y += _velocity.y * deltaTime;

            if (IsBlocked(target))
            {
                if (_velocity.y < 0f) _isGrounded = true;
                _velocity.y = 0f;
            }
            else
            {
                _position.y = target.y;
            }
        }

        private bool IsBlocked(Vector3 proposedPosition) =>
            CollisionManager.Instance.CheckCollision(_world.PlayerId, proposedPosition, SolidLayers);
    }
}