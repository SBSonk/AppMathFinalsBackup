using Core;
using UnityEngine;
using System.Collections.Generic;

public class FireballController
{
    private readonly BoxWorld world;
    public readonly int entityId;
    private readonly float speed;
    private readonly float gravity;
    private readonly float bounceForce;
    
    private Vector3 position;
    private Vector3 velocity;
    private bool isDead;

    private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;

    public FireballController(BoxWorld world, int entityId, Vector3 startPos, int direction, float speed, float gravity, float bounceForce)
    {
        this.world = world;
        this.entityId = entityId;
        this.position = startPos;
        this.speed = speed;
        this.gravity = gravity;
        this.bounceForce = bounceForce;
        
        // Start moving in the facing direction, with a slight downward velocity
        this.velocity = new Vector3(direction * speed, -gravity * 0.1f, 0f);
    }

    public bool Tick(float deltaTime)
    {
        if (isDead || !world.TryGetEntity(entityId, out _)) return false;

        velocity.y -= gravity * deltaTime;

        // Horizontal Movement
        Vector3 targetX = position;
        targetX.x += velocity.x * deltaTime;
        if (CollisionManager.Instance.CheckCollision(entityId, targetX, out _, SolidLayers))
        {
            Die();
            return false; // Hit a wall, destroy
        }
        position.x = targetX.x;

        // Vertical Movement
        Vector3 targetY = position;
        targetY.y += velocity.y * deltaTime;
        if (CollisionManager.Instance.CheckCollision(entityId, targetY, out _, SolidLayers))
        {
            if (velocity.y < 0)
                velocity.y = bounceForce; // Bounce off the floor
            else
                velocity.y = -velocity.y; // Bounce down off a ceiling
            
            targetY.y = position.y;
        }
        else
        {
            position.y = targetY.y;
        }

        // Enemy Collision Check
        if (CollisionManager.Instance.CheckCollision(entityId, position, out List<CustomCollider> hitEnemies, CollisionLayerMask.Enemy))
        {
            world.RemoveEntity(hitEnemies[0].ID); // Kill the enemy
            Die(); // Kill the fireball
            return false;
        }

        // Map Bounds Safety
        if (position.y < -100f)
        {
            Die();
            return false;
        }

        world.MoveEntity(entityId, position);
        return true;
    }

    private void Die()
    {
        isDead = true;
        world.RemoveEntity(entityId);
    }
}