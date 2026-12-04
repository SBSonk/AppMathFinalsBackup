using Core;
using UnityEngine;

public class EnemyController
{
    private readonly BoxWorld world;
    private readonly int entityId;
    private readonly float speed;
    
    private int direction = -1; // -1 for left, 1 for right
    private const CollisionLayerMask SolidLayers = CollisionLayerMask.Environment | CollisionLayerMask.Obstacle;

    public EnemyController(BoxWorld world, int entityId, float speed)
    {
        this.world = world;
        this.entityId = entityId;
        this.speed = speed;
    }

    public void Tick(float deltaTime)
    {
        if (!world.TryGetEntity(entityId, out BoxEntity entity)) return;

        Vector3 currentPos = entity.Position;
        Vector3 proposedPos = currentPos;
        proposedPos.x += direction * speed * deltaTime;

        // 1. Check for Walls
        bool hitWall = CollisionManager.Instance.CheckCollision(entityId, proposedPos, out _, SolidLayers);

        // 2. Check for Ledges (only if we aren't already hitting a wall)
        bool isLedge = false;
        if (!hitWall)
        {
            Vector3 center = proposedPos + entity.Collider.offset;
            Vector3 extents = entity.Collider.HalfSize;

            // Place a small sensor box slightly ahead of the front edge, and slightly below the bottom edge
            Vector3 sensorCenter = center + new Vector3(direction * (extents.x + 0.1f), -extents.y - 0.1f, 0f);
            Vector3 sensorHalfSize = new Vector3(0.05f, 0.05f, extents.z);

            // If nothing overlaps our downward sensor, it's empty air (a ledge)
            isLedge = !CollisionManager.Instance.OverlapBox(sensorCenter, sensorHalfSize, SolidLayers);
        }

        if (hitWall || isLedge)
        {
            direction *= -1; // Turn around
            
            // Recalculate position for this frame in the new direction
            proposedPos = currentPos;
            proposedPos.x += direction * speed * deltaTime;
        }

        world.MoveEntity(entityId, proposedPos);
    }
}