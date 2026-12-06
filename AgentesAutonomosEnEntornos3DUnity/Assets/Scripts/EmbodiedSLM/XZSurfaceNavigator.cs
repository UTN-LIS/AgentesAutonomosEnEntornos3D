// A* 2D en XZ + String Pulling + Fronteras (sin NavMesh)
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public class XZSurfaceNavigator
    {
        public float NodeSpacing { get; }
        public float AgentRadius { get; }
        public float InteractRange { get; }
        public Vector2 MinBounds { get; private set; }
        public Vector2 MaxBounds { get; private set; }

        private readonly Transform agentTransform;
        private readonly Dictionary<Vector2Int, bool> walkabilityCache = new Dictionary<Vector2Int, bool>();
        private readonly HashSet<Vector2Int> inspectedNodes = new HashSet<Vector2Int>();

        private static readonly Vector2Int[] Dirs8 =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1),
            new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        public XZSurfaceNavigator(
            Transform agentTransform,
            float nodeSpacing = 1.0f,
            float agentRadius = 0.36f,
            float interactRange = 1.85f)
        {
            this.agentTransform = agentTransform;
            this.NodeSpacing = nodeSpacing;
            this.AgentRadius = agentRadius;
            this.InteractRange = interactRange;
        }

        public void SetMapBounds(Vector2 minXZ, Vector2 maxXZ)
        {
            MinBounds = minXZ;
            MaxBounds = maxXZ;
            ClearAll();
        }

        public void ClearAll()
        {
            walkabilityCache.Clear();
            inspectedNodes.Clear();
        }

        public void InvalidateArea(Vector3 center, float radius = 3.5f)
        {
            Vector2Int c = WorldToGrid(center);
            int r = Mathf.CeilToInt(radius / NodeSpacing);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    walkabilityCache.Remove(new Vector2Int(c.x + dx, c.y + dz));
                }
            }
        }

        public IEnumerable<Vector2Int> InspectedNodes => inspectedNodes;

        public Vector2Int WorldToGrid(Vector3 pos)
        {
            return new Vector2Int(
                Mathf.RoundToInt(pos.x / NodeSpacing),
                Mathf.RoundToInt(pos.z / NodeSpacing));
        }

        public Vector3 GridToWorld(Vector2Int node)
        {
            return new Vector3(node.x * NodeSpacing, 0f, node.y * NodeSpacing);
        }

        public bool IsWithinBounds(Vector2Int node)
        {
            Vector3 p = GridToWorld(node);
            return p.x >= MinBounds.x && p.x <= MaxBounds.x &&
                   p.z >= MinBounds.y && p.z <= MaxBounds.y;
        }

        public bool IsNodeWalkable(Vector2Int node, InteractableEntity ignoredEntity = null, bool ignoreDoorBarriers = false)
        {
            if (!IsWithinBounds(node)) return false;

            if (ignoredEntity == null && !ignoreDoorBarriers && walkabilityCache.TryGetValue(node, out bool cached))
                return cached;

            Vector3 center = GridToWorld(node) + Vector3.up * 0.6f;
            Vector3 halfExtents = new Vector3(AgentRadius, 0.45f, AgentRadius);
            Collider[] hits = Physics.OverlapBox(center, halfExtents);

            bool blocked = false;
            foreach (var col in hits)
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (agentTransform != null && (col.transform == agentTransform || col.transform.IsChildOf(agentTransform)))
                    continue;

                if (col.GetComponentInParent<ObstacleWall>() != null)
                {
                    blocked = true;
                    break;
                }

                var ent = col.GetComponentInParent<InteractableEntity>();
                if (ent != null && ent.gameObject.activeInHierarchy && ent.blocksMovement)
                {
                    if (ignoredEntity != null && ent == ignoredEntity) continue;
                    if (ignoreDoorBarriers && ent.isDoorBarrier) continue;
                    blocked = true;
                    break;
                }
            }

            bool walkable = !blocked;
            if (ignoredEntity == null && !ignoreDoorBarriers)
                walkabilityCache[node] = walkable;

            return walkable;
        }

        public bool HasClearLineXZ(Vector3 from, Vector3 to, InteractableEntity ignoredEntity = null, bool ignoreDoorBarriers = false)
        {
            Vector3 p0 = new Vector3(from.x, 0.55f, from.z);
            Vector3 p1 = new Vector3(to.x, 0.55f, to.z);
            Vector3 delta = p1 - p0;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            RaycastHit[] hits = Physics.SphereCastAll(p0, AgentRadius * 0.85f, delta.normalized, dist);
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (agentTransform != null && (h.transform == agentTransform || h.transform.IsChildOf(agentTransform)))
                    continue;

                if (h.collider.GetComponentInParent<ObstacleWall>() != null)
                    return false;

                var ent = h.collider.GetComponentInParent<InteractableEntity>();
                if (ent != null && ent.gameObject.activeInHierarchy && ent.blocksMovement)
                {
                    if (ignoredEntity != null && ent == ignoredEntity) continue;
                    if (ignoreDoorBarriers && ent.isDoorBarrier) continue;
                    return false;
                }
            }
            return true;
        }

        public bool CanInteractFromPosition(Vector3 posXZ, InteractableEntity target, bool ignoreDoorBarriers = false)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;

            Vector3 probe = new Vector3(posXZ.x, 0.55f, posXZ.z);
            Collider col = target.GetComponentInChildren<Collider>();
            Vector3 closest = col != null ? col.ClosestPoint(probe) : target.transform.position;
            Vector3 diff = new Vector3(closest.x - probe.x, 0f, closest.z - probe.z);
            float dist = diff.magnitude;

            if (dist > InteractRange) return false;
            if (dist < 0.1f) return true;

            RaycastHit[] hits = Physics.RaycastAll(probe, diff.normalized, dist - 0.05f);
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (agentTransform != null && (h.transform == agentTransform || h.transform.IsChildOf(agentTransform)))
                    continue;
                if (h.transform == target.transform || h.transform.IsChildOf(target.transform))
                    continue;
                if (h.collider.GetComponentInParent<ObstacleWall>() != null)
                    return false;

                var otherEnt = h.collider.GetComponentInParent<InteractableEntity>();
                if (otherEnt != null && otherEnt.isDoorBarrier && !ignoreDoorBarriers && otherEnt.gameObject.activeInHierarchy)
                    return false;
            }
            return true;
        }

        public List<Vector3> FindPathToEntity(
            Vector3 startPos,
            InteractableEntity target,
            out float pathLengthM,
            bool ignoreDoorBarriers = false)
        {
            pathLengthM = 999f;
            if (target == null || !target.gameObject.activeInHierarchy) return null;

            if (CanInteractFromPosition(startPos, target, ignoreDoorBarriers))
            {
                pathLengthM = 0f;
                return new List<Vector3>();
            }

            Vector2Int startNode = FindNearestWalkableNode(startPos, ignoreDoorBarriers);
            Vector2Int goalHint = WorldToGrid(target.transform.position);

            return RunAStar(
                startNode,
                startPos,
                node => CanInteractFromPosition(GridToWorld(node), target, ignoreDoorBarriers),
                node => Vector3.Distance(GridToWorld(node), GridToWorld(goalHint)),
                target,
                ignoreDoorBarriers,
                out pathLengthM);
        }

        public List<Vector3> FindPathToPoint(Vector3 startPos, Vector3 goalPos, out float pathLengthM, bool ignoreDoorBarriers = false)
        {
            pathLengthM = 999f;
            Vector2Int startNode = FindNearestWalkableNode(startPos, ignoreDoorBarriers);
            Vector2Int goalNode = FindNearestWalkableNode(goalPos, ignoreDoorBarriers);

            return RunAStar(
                startNode,
                startPos,
                node => node == goalNode,
                node => Vector3.Distance(GridToWorld(node), GridToWorld(goalNode)),
                null,
                ignoreDoorBarriers,
                out pathLengthM);
        }

        public List<Vector3> FindPathToNearestFrontier(Vector3 startPos, out float pathLengthM)
        {
            pathLengthM = 999f;
            Vector2Int startNode = FindNearestWalkableNode(startPos, false);

            // BFS desde startNode hasta encontrar el primer nodo transitable aún no inspeccionado
            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int> { startNode };
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(startNode);

            Vector2Int? foundFrontier = null;
            int safety = 0;

            while (queue.Count > 0 && safety < 2500)
            {
                safety++;
                Vector2Int curr = queue.Dequeue();

                if (!inspectedNodes.Contains(curr) && curr != startNode)
                {
                    foundFrontier = curr;
                    break;
                }

                for (int i = 0; i < 4; i++) // expansión cardinal para fronteras limpias
                {
                    Vector2Int next = curr + Dirs8[i];
                    if (visited.Contains(next)) continue;
                    if (!IsNodeWalkable(next)) continue;

                    visited.Add(next);
                    cameFrom[next] = curr;
                    queue.Enqueue(next);
                }
            }

            if (!foundFrontier.HasValue) return null;

            return FindPathToPoint(startPos, GridToWorld(foundFrontier.Value), out pathLengthM, false);
        }

        public void MarkFOVInspected(Vector3 eyePos, Vector3 forwardXZ, float viewDistance, float fovAngle)
        {
            Vector2Int originNode = WorldToGrid(eyePos);
            inspectedNodes.Add(originNode);

            int rangeNodes = Mathf.CeilToInt(viewDistance / NodeSpacing);
            float halfFov = fovAngle * 0.5f;

            for (int dx = -rangeNodes; dx <= rangeNodes; dx++)
            {
                for (int dz = -rangeNodes; dz <= rangeNodes; dz++)
                {
                    Vector2Int node = new Vector2Int(originNode.x + dx, originNode.y + dz);
                    if (inspectedNodes.Contains(node) || !IsWithinBounds(node)) continue;

                    Vector3 worldPos = GridToWorld(node);
                    Vector3 toNode = new Vector3(worldPos.x - eyePos.x, 0f, worldPos.z - eyePos.z);
                    float dist = toNode.magnitude;

                    if (dist > viewDistance || dist < 0.05f) continue;
                    if (Vector3.Angle(forwardXZ, toNode.normalized) > halfFov) continue;

                    if (!IsRayBlockedByWallOrDoor(eyePos, toNode.normalized, dist - 0.15f))
                    {
                        inspectedNodes.Add(node);
                    }
                }
            }
        }

        public bool IsRayBlockedByWallOrDoor(Vector3 origin, Vector3 dirNormalized, float distance, InteractableEntity ignoredTarget = null)
        {
            if (distance <= 0.05f) return false;
            RaycastHit[] hits = Physics.RaycastAll(origin, dirNormalized, distance);
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (agentTransform != null && (h.transform == agentTransform || h.transform.IsChildOf(agentTransform)))
                    continue;
                if (ignoredTarget != null && (h.transform == ignoredTarget.transform || h.transform.IsChildOf(ignoredTarget.transform)))
                    continue;

                if (h.collider.GetComponentInParent<ObstacleWall>() != null)
                    return true;

                var ent = h.collider.GetComponentInParent<InteractableEntity>();
                if (ent != null && ent.isDoorBarrier && ent.gameObject.activeInHierarchy)
                    return true;
            }
            return false;
        }

        private Vector2Int FindNearestWalkableNode(Vector3 worldPos, bool ignoreDoorBarriers)
        {
            Vector2Int center = WorldToGrid(worldPos);
            if (IsNodeWalkable(center, null, ignoreDoorBarriers)) return center;

            for (int r = 1; r <= 3; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        Vector2Int cand = new Vector2Int(center.x + dx, center.y + dz);
                        if (IsNodeWalkable(cand, null, ignoreDoorBarriers)) return cand;
                    }
                }
            }
            return center;
        }

        private List<Vector3> RunAStar(
            Vector2Int startNode,
            Vector3 exactStartPos,
            System.Func<Vector2Int, bool> isGoal,
            System.Func<Vector2Int, float> heuristic,
            InteractableEntity ignoredEntity,
            bool ignoreDoorBarriers,
            out float pathLengthM)
        {
            pathLengthM = 999f;

            var openList = new List<Vector2Int> { startNode };
            var openSet = new HashSet<Vector2Int> { startNode };
            var closedSet = new HashSet<Vector2Int>();
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float> { [startNode] = 0f };
            var fScore = new Dictionary<Vector2Int, float> { [startNode] = heuristic(startNode) };

            int iterations = 0;
            const int maxIterations = 3500;

            while (openList.Count > 0 && iterations < maxIterations)
            {
                iterations++;

                // Extraer nodo con menor fScore
                int bestIdx = 0;
                float bestF = fScore[openList[0]];
                for (int i = 1; i < openList.Count; i++)
                {
                    float f = fScore[openList[i]];
                    if (f < bestF)
                    {
                        bestF = f;
                        bestIdx = i;
                    }
                }

                Vector2Int current = openList[bestIdx];
                openList.RemoveAt(bestIdx);
                openSet.Remove(current);

                if (isGoal(current))
                {
                    List<Vector3> rawPath = ReconstructPath(cameFrom, current);
                    List<Vector3> smoothPath = SmoothPath(exactStartPos, rawPath, ignoredEntity, ignoreDoorBarriers);
                    pathLengthM = ComputePolylineLength(exactStartPos, smoothPath);
                    return smoothPath;
                }

                closedSet.Add(current);

                foreach (var dir in Dirs8)
                {
                    Vector2Int neighbor = current + dir;
                    if (closedSet.Contains(neighbor)) continue;
                    if (!IsNodeWalkable(neighbor, null, ignoreDoorBarriers)) continue;

                    // Prevenir recorte diagonal de esquinas
                    if (dir.x != 0 && dir.y != 0)
                    {
                        Vector2Int adj1 = new Vector2Int(current.x + dir.x, current.y);
                        Vector2Int adj2 = new Vector2Int(current.x, current.y + dir.y);
                        if (!IsNodeWalkable(adj1, null, ignoreDoorBarriers) ||
                            !IsNodeWalkable(adj2, null, ignoreDoorBarriers))
                            continue;
                    }

                    float stepCost = (dir.x != 0 && dir.y != 0) ? NodeSpacing * 1.4142135f : NodeSpacing;
                    float tentativeG = gScore[current] + stepCost;

                    if (!gScore.TryGetValue(neighbor, out float existingG) || tentativeG < existingG)
                    {
                        cameFrom[neighbor] = current;
                        gScore[neighbor] = tentativeG;
                        fScore[neighbor] = tentativeG + heuristic(neighbor);
                        if (!openSet.Contains(neighbor))
                        {
                            openList.Add(neighbor);
                            openSet.Add(neighbor);
                        }
                    }
                }
            }

            return null;
        }

        private List<Vector3> ReconstructPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int current)
        {
            var points = new List<Vector3> { GridToWorld(current) };
            while (cameFrom.TryGetValue(current, out Vector2Int prev))
            {
                current = prev;
                points.Add(GridToWorld(current));
            }
            points.Reverse();
            if (points.Count > 1) points.RemoveAt(0); // quitar nodo de inicio
            return points;
        }

        private List<Vector3> SmoothPath(
            Vector3 startPos,
            List<Vector3> rawPath,
            InteractableEntity ignoredEntity,
            bool ignoreDoorBarriers)
        {
            if (rawPath == null || rawPath.Count <= 1) return rawPath;

            var smoothed = new List<Vector3>();
            Vector3 anchor = new Vector3(startPos.x, 0f, startPos.z);
            int idx = 0;

            while (idx < rawPath.Count)
            {
                int furthest = idx;
                for (int probe = rawPath.Count - 1; probe > idx; probe--)
                {
                    if (HasClearLineXZ(anchor, rawPath[probe], ignoredEntity, ignoreDoorBarriers))
                    {
                        furthest = probe;
                        break;
                    }
                }
                smoothed.Add(rawPath[furthest]);
                anchor = rawPath[furthest];
                idx = furthest + 1;
            }

            return smoothed;
        }

        public static float ComputePolylineLength(Vector3 startPos, List<Vector3> waypoints)
        {
            if (waypoints == null || waypoints.Count == 0) return 0f;
            float total = 0f;
            Vector3 prev = new Vector3(startPos.x, 0f, startPos.z);
            foreach (var wp in waypoints)
            {
                Vector3 curr = new Vector3(wp.x, 0f, wp.z);
                total += Vector3.Distance(prev, curr);
                prev = curr;
            }
            return total;
        }
    }
}