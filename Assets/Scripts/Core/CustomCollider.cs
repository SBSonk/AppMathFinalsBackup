using System;
using System.Collections.Generic;
using Helpers;
using UnityEngine;

namespace Core
{
    public enum CollisionLayer
    {
        Player,
        Enemy,
        Projectile,
        Environment,
        Pickup,
        Obstacle,
        DeathZone,
    }

    [Flags]
    public enum CollisionLayerMask
    {
        None = 0,
        Player = 1 << 0,
        Enemy = 1 << 1,
        Projectile = 1 << 2,
        Environment = 1 << 3,
        Pickup = 1 << 4,
        Obstacle = 1 << 5,
        DeathZone = 1 << 6,
        All = ~0
    }

    public enum ColliderType
    {
        Sphere = 0,
        Cube = 1
    }

    public class CustomCollider
    {
        public int ID { get; internal set; } = -1;
        public bool Enabled { get; set; } = true;

        public CollisionLayer layer = CollisionLayer.Environment;
        public ColliderType colliderType = ColliderType.Cube;
        public CollisionLayerMask layersToCheck = CollisionLayerMask.None;

        public Vector3 basePosition;
        public Vector3 offset = Vector3.zero;
        public float radius = 0.5f;
        public Vector3 size = Vector3.one;
        public Matrix4x4 Matrix { get; set; } = Matrix4x4.identity;

        public event Action<CustomCollider> CollisionEnter;
        public event Action<CustomCollider> CollisionStay;
        public event Action<CustomCollider> CollisionExit;

        private readonly HashSet<CustomCollider> _currentFrameCollisions = new HashSet<CustomCollider>();
        private readonly HashSet<CustomCollider> _activeCollisions = new HashSet<CustomCollider>();
        private readonly List<CustomCollider> _exitBuffer = new List<CustomCollider>();

        public Vector3 Position => basePosition + offset;

        public Vector3 HalfSize
        {
            get
            {
                if (colliderType == ColliderType.Cube)
                {
                    float z = Mathf.Approximately(size.z, 0f) ? 1f : Mathf.Abs(size.z);
                    return new Vector3(
                        Mathf.Abs(size.x) * 0.5f,
                        Mathf.Abs(size.y) * 0.5f,
                        z * 0.5f
                    );
                }
                return Vector3.one * radius;
            }
        }

        public IReadOnlyCollection<CustomCollider> ActiveCollisions => _activeCollisions;

        public CustomCollider(
            Vector3 position,
            Vector3 size,
            CollisionLayer layer = CollisionLayer.Environment,
            CollisionLayerMask layersToCheck = CollisionLayerMask.None,
            ColliderType colliderType = ColliderType.Cube,
            float radius = 0.5f)
        {
            this.basePosition = position;
            this.size = size;
            this.layer = layer;
            this.layersToCheck = layersToCheck;
            this.colliderType = colliderType;
            this.radius = radius;
        }

        public void UpdateBounds(Vector3 position, Vector3 newSize)
        {
            basePosition = position;
            size = newSize;
        }

        internal void BeginCollisionFrame() => _currentFrameCollisions.Clear();

        internal void ProcessOverlap(CustomCollider other)
        {
            if (other == null) return;
            _currentFrameCollisions.Add(other);
            if (_activeCollisions.Add(other))
            {
                CollisionEnter?.Invoke(other);
            }
        }

        internal void EndCollisionFrame()
        {
            foreach (var other in _currentFrameCollisions)
            {
                if (other != null && other.Enabled)
                    CollisionStay?.Invoke(other);
            }

            if (_activeCollisions.Count > 0)
            {
                _exitBuffer.Clear();
                foreach (var other in _activeCollisions)
                {
                    if (other == null || !other.Enabled || !_currentFrameCollisions.Contains(other))
                        _exitBuffer.Add(other);
                }

                for (int i = 0; i < _exitBuffer.Count; i++)
                {
                    var other = _exitBuffer[i];
                    _activeCollisions.Remove(other);
                    if (other != null)
                        CollisionExit?.Invoke(other);
                }
            }
        }

        internal void HandleUnregistered()
        {
            if (_activeCollisions.Count > 0)
            {
                _exitBuffer.Clear();
                _exitBuffer.AddRange(_activeCollisions);
                _activeCollisions.Clear();

                for (int i = 0; i < _exitBuffer.Count; i++)
                {
                    var other = _exitBuffer[i];
                    if (other != null)
                        CollisionExit?.Invoke(other);
                }
            }
            _currentFrameCollisions.Clear();
            _exitBuffer.Clear();
        }

        public static bool CheckOverlap(CustomCollider a, CustomCollider b)
        {
            if (a == null || b == null) return false;
            return CheckOverlapAtPosition(a, a.Position, b);
        }

        public static bool CheckOverlapAtPosition(CustomCollider source, Vector3 sourceCenter, CustomCollider target)
        {
            if (source == null || target == null) return false;

            bool srcSphere = source.colliderType == ColliderType.Sphere;
            bool tgtSphere = target.colliderType == ColliderType.Sphere;

            if (srcSphere && tgtSphere)
                return CollisionHelper.SphereToSphere(sourceCenter, source.radius, target.Position, target.radius);

            if (!srcSphere && !tgtSphere)
                return CollisionHelper.BoxToBox(sourceCenter, source.HalfSize, target.Position, target.HalfSize);

            if (!srcSphere && tgtSphere)
                return CollisionHelper.BoxToSphere(sourceCenter, source.HalfSize, target.Position, target.radius);

            return CollisionHelper.BoxToSphere(target.Position, target.HalfSize, sourceCenter, source.radius);
        }
    }
}