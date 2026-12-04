using System;
using System.Collections.Generic;
using Helpers;
using UnityEngine;

namespace Core
{
    public class CollisionManager : MonoBehaviour
    {
        private static CollisionManager _instance;

        public static CollisionManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("CollisionManager");
                    _instance = go.AddComponent<CollisionManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        private readonly Dictionary<int, CustomCollider> _collidersById = new Dictionary<int, CustomCollider>();
        private readonly List<CustomCollider> _allColliders = new List<CustomCollider>();
        private List<CustomCollider>[] _layerGroups;
        private int _nextID = 0;

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureLayerGroupsInitialized();
        }

        private void EnsureLayerGroupsInitialized()
        {
            if (_layerGroups != null) return;

            int layerCount = Enum.GetValues(typeof(CollisionLayer)).Length;
            _layerGroups = new List<CustomCollider>[layerCount];
            for (int i = 0; i < layerCount; i++)
            {
                _layerGroups[i] = new List<CustomCollider>();
            }
        }

        public int RegisterCollider(CustomCollider collider)
        {
            if (collider == null) return -1;
            EnsureLayerGroupsInitialized();

            if (collider.ID != -1 && _collidersById.ContainsKey(collider.ID))
            {
                return collider.ID;
            }

            int id = _nextID++;
            collider.ID = id;
            _collidersById[id] = collider;
            _allColliders.Add(collider);

            int layerIndex = (int)collider.layer;
            if (layerIndex >= 0 && layerIndex < _layerGroups.Length && !_layerGroups[layerIndex].Contains(collider))
            {
                _layerGroups[layerIndex].Add(collider);
            }

            return id;
        }

        public void UnregisterCollider(int id)
        {
            if (_collidersById.TryGetValue(id, out CustomCollider collider))
            {
                UnregisterCollider(collider);
            }
        }

        public void UnregisterCollider(CustomCollider collider)
        {
            if (collider == null) return;
            EnsureLayerGroupsInitialized();

            _collidersById.Remove(collider.ID);
            _allColliders.Remove(collider);

            int layerIndex = (int)collider.layer;
            if (layerIndex >= 0 && layerIndex < _layerGroups.Length)
            {
                _layerGroups[layerIndex].Remove(collider);
            }

            collider.HandleUnregistered();
            collider.ID = -1;
        }

        public bool TryGetCollider(int id, out CustomCollider collider)
        {
            return _collidersById.TryGetValue(id, out collider);
        }

        public void UpdateCollider(int id, Vector3 position, Vector3 size)
        {
            if (_collidersById.TryGetValue(id, out CustomCollider collider))
            {
                collider.UpdateBounds(position, size);
            }
        }

        public void UpdateMatrix(int id, Matrix4x4 matrix)
        {
            if (_collidersById.TryGetValue(id, out CustomCollider collider))
            {
                collider.Matrix = matrix;
            }
        }

        public Matrix4x4 GetMatrix(int id)
        {
            return _collidersById.TryGetValue(id, out CustomCollider collider)
                ? collider.Matrix
                : Matrix4x4.identity;
        }

        public void PerformCollisionChecks()
        {
            EnsureLayerGroupsInitialized();

            int count = _allColliders.Count;
            for (int i = 0; i < count; i++)
            {
                _allColliders[i]?.BeginCollisionFrame();
            }

            for (int i = 0; i < count; i++)
            {
                CustomCollider colA = _allColliders[i];
                if (colA == null || !colA.Enabled) continue;

                for (int j = i + 1; j < count; j++)
                {
                    CustomCollider colB = _allColliders[j];
                    if (colB == null || !colB.Enabled) continue;

                    bool aChecksB = ((int)colA.layersToCheck & (1 << (int)colB.layer)) != 0;
                    bool bChecksA = ((int)colB.layersToCheck & (1 << (int)colA.layer)) != 0;

                    if (!aChecksB && !bChecksA) continue;

                    if (CustomCollider.CheckOverlap(colA, colB))
                    {
                        if (aChecksB) colA.ProcessOverlap(colB);
                        if (bChecksA) colB.ProcessOverlap(colA);
                    }
                }
            }

            for (int i = 0; i < count; i++)
            {
                CustomCollider col = _allColliders[i];
                if (col != null && col.Enabled)
                {
                    col.EndCollisionFrame();
                }
            }
        }

        public bool CheckCollision(
            int id,
            Vector3 proposedBasePosition,
            out List<CustomCollider> collidingColliders,
            CollisionLayerMask mask = CollisionLayerMask.All)
        {
            collidingColliders = new List<CustomCollider>();
            if (!_collidersById.TryGetValue(id, out CustomCollider current))
                return false;

            Vector3 testCenter = proposedBasePosition + current.offset;
            EnsureLayerGroupsInitialized();

            for (int layerIndex = 0; layerIndex < _layerGroups.Length; layerIndex++)
            {
                if (((int)mask & (1 << layerIndex)) == 0) continue;

                List<CustomCollider> group = _layerGroups[layerIndex];
                for (int i = 0; i < group.Count; i++)
                {
                    CustomCollider other = group[i];
                    if (other == null || !other.Enabled || other.ID == id) continue;

                    if (OverlapsShape(current, testCenter, other))
                    {
                        collidingColliders.Add(other);
                    }
                }
            }

            return collidingColliders.Count > 0;
        }

        public bool OverlapBox(Vector3 center, Vector3 halfSize, CollisionLayerMask mask, List<CustomCollider> results = null)
        {
            results?.Clear();
            EnsureLayerGroupsInitialized();
            bool found = false;

            for (int layerIndex = 0; layerIndex < _layerGroups.Length; layerIndex++)
            {
                if (((int)mask & (1 << layerIndex)) == 0) continue;

                List<CustomCollider> group = _layerGroups[layerIndex];
                for (int i = 0; i < group.Count; i++)
                {
                    CustomCollider col = group[i];
                    if (col == null || !col.Enabled) continue;

                    bool overlap = col.colliderType == ColliderType.Sphere
                        ? CollisionHelper.BoxToSphere(center, halfSize, col.Position, col.radius)
                        : CollisionHelper.BoxToBox(center, halfSize, col.Position, col.HalfSize);

                    if (overlap)
                    {
                        found = true;
                        results?.Add(col);
                    }
                }
            }

            return found;
        }

        private static bool OverlapsShape(CustomCollider source, Vector3 sourceCenter, CustomCollider target)
        {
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