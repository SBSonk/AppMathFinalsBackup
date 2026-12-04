using System;
using Core;
using UnityEngine;

public class PlayerController
{
    private readonly BoxWorld world;
    private readonly PlayerCameraFollow cameraFollow;
    private readonly float speed;
    private readonly float gravity;
    private readonly float fallGravityMultiplier;
    private readonly float jumpForce;
    private readonly float coyoteTimeDuration;
    private readonly float jumpBufferTimeDuration;

    private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;

    private Vector3 position;
    private Vector3 velocity;
    private Vector3 spawnPosition;
    private bool isGrounded;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private float invincibilityTimer; 

    public bool hasFirePower = false;
    public bool hasWon = false; 
    public bool isDead = false; 
    private int facingDirection = 1; 
    
    public bool IsInvincible => invincibilityTimer > 0f;

    public Action<Vector3, int> OnShoot;
    public Action OnDie;
    public Action OnWin;
    public Action<int> OnPowerupCollected; 

    // fallGravityMultiplier changed to 0.5f default to make falling slower than rising
    public PlayerController(BoxWorld world, PlayerCameraFollow cameraFollow, Vector3 startPosition, 
                            float speed, float gravity, float fallGravityMultiplier = 0.5f, float jumpForce = 15f, 
                            float coyoteTime = 0.2f, float jumpBufferTime = 0.2f)
    {
        this.world = world;
        this.cameraFollow = cameraFollow;
        this.speed = speed;
        this.gravity = gravity;
        this.fallGravityMultiplier = fallGravityMultiplier;
        this.jumpForce = jumpForce;
        this.coyoteTimeDuration = coyoteTime;
        this.jumpBufferTimeDuration = jumpBufferTime;
        
        position = startPosition;
        spawnPosition = startPosition;
    }

    public void Tick(float deltaTime)
    {
        if (hasWon || isDead) return;

        if (invincibilityTimer > 0f)
        {
            invincibilityTimer -= deltaTime;
        }

        UpdateTimers(deltaTime);
        HandleJump();
        HandleShooting();
        ApplyGravity(deltaTime);
        MoveHorizontal(deltaTime);
        MoveVertical(deltaTime);
        
        CheckTriggers();

        world.MovePlayer(position);
        cameraFollow?.SetPlayerPosition(position);
    }

    public void SetInvincible(float duration)
    {
        invincibilityTimer = duration;
    }

    private void HandleShooting()
    {
        if (hasFirePower && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
        {
            Vector3 spawnPos = position + new Vector3(facingDirection * 0.5f, 0.5f, 0);
            OnShoot?.Invoke(spawnPos, facingDirection);
        }
    }

    private void CheckTriggers()
    {
        if (CollisionManager.Instance.CheckCollision(world.PlayerId, position, out var hits, CollisionLayerMask.Enemy | CollisionLayerMask.Pickup | CollisionLayerMask.DeathZone))
        {
            foreach (var hit in hits)
            {
                if (hit.layer == CollisionLayer.DeathZone)
                {
                    if (!IsInvincible)
                    {
                        Die();
                        break; 
                    }
                }
                else if (hit.layer == CollisionLayer.Pickup)
                {
                    if (hit.ID == world.FlagId)
                    {
                        hasWon = true;
                        OnWin?.Invoke();
                        break;
                    }
                    else
                    {
                        OnPowerupCollected?.Invoke(hit.ID);
                        world.RemoveEntity(hit.ID);
                    }
                }
                else if (hit.layer == CollisionLayer.Enemy)
                {
                    if (IsInvincible)
                    {
                        world.RemoveEntity(hit.ID);
                    }
                    else
                    {
                        float enemyCenterY = hit.Position.y;
                        if (velocity.y < 0 && position.y > enemyCenterY - 0.2f) 
                        {
                            velocity.y = jumpForce; 
                            world.RemoveEntity(hit.ID); 
                        }
                        else
                        {
                            Die();
                            break;
                        }
                    }
                }
            }
        }
    }

    public void Die()
    {
        OnDie?.Invoke(); 
    }

    public void Respawn()
    {
        position = spawnPosition;
        velocity = Vector3.zero;
        isGrounded = false;
        hasFirePower = false; 
        isDead = false;
        invincibilityTimer = 0f; 
        
        world.MovePlayer(position);
        cameraFollow?.SetPlayerPosition(position);
    }

    private void UpdateTimers(float deltaTime)
    {
        bool actuallyGrounded = velocity.y <= 0 && IsBlocked(position + Vector3.down * 0.05f);

        if (actuallyGrounded)
        {
            coyoteTimer = coyoteTimeDuration;
            isGrounded = true;
        }
        else
        {
            coyoteTimer -= deltaTime;
            isGrounded = false;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpBufferTimer = jumpBufferTimeDuration;
        }
        else
        {
            jumpBufferTimer -= deltaTime;
        }
    }

    private void HandleJump()
    {
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            velocity.y = jumpForce;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            isGrounded = false;
        }
    }

    private void ApplyGravity(float deltaTime)
    {
        if (!isGrounded)
        {
            float activeGravity = gravity;
            
            // Fast up, slow down: Reduce gravity when falling
            if (velocity.y < 0)
            {
                activeGravity *= fallGravityMultiplier;
            }
            
            velocity.y -= activeGravity * deltaTime;
        }
        else if (velocity.y < 0)
        {
            velocity.y = 0;
        }
    }

    private void MoveHorizontal(float deltaTime)
    {
        float input = 0;
        if (Input.GetKey(KeyCode.A)) input -= 1;
        if (Input.GetKey(KeyCode.D)) input += 1;

        if (input != 0)
        {
            facingDirection = input > 0 ? 1 : -1;
        }

        // Halve horizontal speed if the player is in the air
        float currentSpeed = isGrounded ? speed : speed * 0.5f;

        Vector3 target = position;
        target.x += input * currentSpeed * deltaTime;

        if (!IsBlocked(target))
        {
            position.x = target.x;
        }
    }

    private void MoveVertical(float deltaTime)
    {
        if (velocity.y == 0) return;

        Vector3 target = position;
        target.y += velocity.y * deltaTime;

        if (IsBlocked(target))
        {
            if (velocity.y < 0) isGrounded = true;
            velocity.y = 0;
        }
        else
        {
            position.y = target.y;
        }
    }

    private bool IsBlocked(Vector3 proposedPosition)
    {
        return CollisionManager.Instance.CheckCollision(world.PlayerId, proposedPosition, out _, SolidLayers);
    }
}