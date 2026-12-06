// Agente orientado a eventos (FOV, odometría, batch, Gizmos)
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public class EpisodeExecutionResult
    {
        public bool success;
        public string terminationReason; // COMPLETED | TIMEOUT | STALLED | LOOP | HAZARD_FAIL
        public float wallTimeS;
        public float distanceTraveledM;
        public int subgoalsCompleted;
        public int subgoalsTotal;
    }

    public class CognitiveAgentXZ : MonoBehaviour
    {
        [Header("Locomoción XZ (Sin NavMesh)")]
        public float moveSpeed = 7.5f;
        public float turnSpeed = 540f;
        public float nodeSpacing = 1.0f;
        public float agentRadius = 0.36f;
        public float interactRange = 1.85f;

        [Header("Sensores Visuales Egocéntricos")]
        public float viewDistance = 24f;
        public float fovAngle = 110f;
        public bool showGizmos = true;

        [Header("Límites de Seguridad del Episodio")]
        public float episodeTimeoutS = 120f;
        public int maxCognitiveEvents = 45;

        private XZSurfaceNavigator navigator;
        private List<InteractableEntity> sceneEntities = new List<InteractableEntity>();
        private Dictionary<string, InteractableEntity> entityMap = new Dictionary<string, InteractableEntity>();

        private readonly List<string> inventory = new List<string>();
        private readonly HashSet<string> activatedEntities = new HashSet<string>();
        private readonly HashSet<string> discoveredIds = new HashSet<string>();
        private readonly HashSet<string> usefulIds = new HashSet<string>();
        private readonly HashSet<string> uselessIds = new HashSet<string>();
        private readonly HashSet<string> hazardIds = new HashSet<string>();

        private List<Vector3> activePath = new List<Vector3>();
        private float distanceTraveledM = 0f;
        private int subgoalsCompleted = 0;
        private int subgoalsTotal = 0;

        public XZSurfaceNavigator Navigator => navigator;

        public void PrepareNavigator(Vector2 minXZ, Vector2 maxXZ)
        {
            navigator = new XZSurfaceNavigator(transform, nodeSpacing, agentRadius, interactRange);
            navigator.SetMapBounds(minXZ, maxXZ);
        }

        public IEnumerator RunEpisode(
            CognitiveApiClient api,
            string agentId,
            string scenarioId,
            string mission,
            List<InteractableEntity> entities,
            Action<EpisodeExecutionResult> onFinished)
        {
            sceneEntities = entities;
            entityMap.Clear();
            inventory.Clear();
            activatedEntities.Clear();
            discoveredIds.Clear();
            usefulIds.Clear();
            uselessIds.Clear();
            hazardIds.Clear();
            activePath.Clear();

            distanceTraveledM = 0f;
            subgoalsCompleted = 0;
            subgoalsTotal = 0;

            foreach (var e in sceneEntities)
            {
                entityMap[e.entityId] = e;
                if (e.countsAsSubgoal) subgoalsTotal++;
            }

            float episodeStartTime = Time.realtimeSinceStartup;
            int cognitiveEvents = 0;
            int consecutiveEmptyExplores = 0;

            string pendingEvent = "MISSION_START";
            string lastObservation = "OBSERVATION: Agent spawned at starting location.";
            string lastInteractedId = "";
            bool? lastInteractionSucceeded = null;
            List<EntityStateDTO> pendingSpotted = new List<EntityStateDTO>();

            // Barrido inicial rápido de 360° en el punto de spawn para percepción egocéntrica inicial
            yield return StartCoroutine(PerformInitialScan(pendingSpotted));

            bool finished = false;
            bool success = false;
            string termReason = "TIMEOUT";

            while (!finished)
            {
                float elapsed = Time.realtimeSinceStartup - episodeStartTime;
                if (elapsed >= episodeTimeoutS)
                {
                    termReason = "TIMEOUT";
                    break;
                }
                if (cognitiveEvents >= maxCognitiveEvents)
                {
                    termReason = "LOOP";
                    break;
                }

                // 1. Construir DTO cognitivo y consultar /plan_goal
                cognitiveEvents++;
                var req = BuildPlanGoalRequest(
                    agentId, scenarioId, mission, pendingEvent,
                    lastObservation, lastInteractedId, lastInteractionSucceeded, pendingSpotted);

                pendingSpotted.Clear();
                lastInteractionSucceeded = null;
                lastInteractedId = "";

                PlanGoalResponseDTO plan = null;
                yield return StartCoroutine(api.PlanGoal(req, res => plan = res));

                if (plan == null)
                {
                    termReason = "STALLED";
                    break;
                }

                // Actualizar clasificación visual para Gizmos
                foreach (var id in plan.useful_ids) usefulIds.Add(id);
                foreach (var id in plan.useless_ids) uselessIds.Add(id);
                foreach (var id in plan.hazard_ids) hazardIds.Add(id);

                // 2. Ejecutar la directiva devuelta por kev-0.8b
                if (plan.directive == "EXPLORE" || string.IsNullOrEmpty(plan.target_id) || plan.target_id == "EXPLORE")
                {
                    var frontierPath = navigator.FindPathToNearestFrontier(transform.position, out _);
                    if (frontierPath == null || frontierPath.Count == 0)
                    {
                        // Intentar un giro panorámico antes de declarar FRONTIER_EXHAUSTED
                        yield return StartCoroutine(PerformInitialScan(pendingSpotted));
                        if (pendingSpotted.Count > 0)
                        {
                            pendingEvent = "NEW_ENTITY_SPOTTED";
                            lastObservation = $"OBSERVATION: Panorama scan revealed {pendingSpotted.Count} new entity(ies).";
                            consecutiveEmptyExplores = 0;
                            continue;
                        }

                        consecutiveEmptyExplores++;
                        if (consecutiveEmptyExplores >= 2)
                        {
                            termReason = "STALLED";
                            break;
                        }
                        pendingEvent = "FRONTIER_EXHAUSTED";
                        lastObservation = "OBSERVATION: All reachable areas have been visually inspected.";
                        continue;
                    }

                    consecutiveEmptyExplores = 0;
                    bool interrupted = false;
                    yield return StartCoroutine(FollowPathXZ(frontierPath, pendingSpotted, wasInterrupted => interrupted = wasInterrupted));

                    if (interrupted && pendingSpotted.Count > 0)
                    {
                        pendingEvent = "NEW_ENTITY_SPOTTED";
                        lastObservation = $"OBSERVATION: Spotted new entity while exploring.";
                    }
                    else
                    {
                        // Al llegar a la frontera, escanear alrededor
                        yield return StartCoroutine(PerformInitialScan(pendingSpotted));
                        pendingEvent = pendingSpotted.Count > 0 ? "NEW_ENTITY_SPOTTED" : "FRONTIER_REACHED";
                        lastObservation = pendingSpotted.Count > 0
                            ? "OBSERVATION: Discovered new entity at exploration frontier."
                            : "OBSERVATION: Reached exploration frontier.";
                    }
                }
                else
                {
                    consecutiveEmptyExplores = 0;
                    List<string> queue = (plan.target_queue != null && plan.target_queue.Count > 0)
                        ? new List<string>(plan.target_queue)
                        : new List<string> { plan.target_id };

                    for (int qIdx = 0; qIdx < queue.Count; qIdx++)
                    {
                        string tid = queue[qIdx];
                        if (!entityMap.TryGetValue(tid, out InteractableEntity target) || !target.gameObject.activeInHierarchy)
                        {
                            pendingEvent = "TARGET_UNREACHABLE";
                            lastObservation = $"OBSERVATION: Target {tid} is no longer active.";
                            lastInteractedId = tid;
                            break;
                        }

                        var path = navigator.FindPathToEntity(transform.position, target, out _);
                        if (path == null)
                        {
                            pendingEvent = "TARGET_UNREACHABLE";
                            lastObservation = $"OBSERVATION: No walkable XZ path to {tid}.";
                            lastInteractedId = tid;
                            break;
                        }

                        bool interrupted = false;
                        if (path.Count > 0)
                        {
                            yield return StartCoroutine(FollowPathXZ(path, pendingSpotted, wasInterrupted => interrupted = wasInterrupted));
                        }

                        // Interrupción cognitiva si se avista un objeto nuevo en camino (solo si no estamos ya en rango de interacción)
                        if (interrupted && pendingSpotted.Count > 0 && !navigator.CanInteractFromPosition(transform.position, target))
                        {
                            pendingEvent = "NEW_ENTITY_SPOTTED";
                            lastObservation = $"OBSERVATION: Spotted new entity while navigating toward {tid}.";
                            break;
                        }

                        // Orientarse hacia el objetivo e interactuar
                        yield return StartCoroutine(TurnTowardsXZ(target.transform.position));

                        bool interactedOk = target.TryInteract(
                            inventory,
                            activatedEntities,
                            out string obs,
                            out bool missionDone,
                            out bool hazardFail);

                        lastObservation = obs;
                        lastInteractedId = tid;
                        lastInteractionSucceeded = interactedOk;

                        // Si el objeto desapareció (puerta abierta o ítem recogido), invalidar caché A* local y re-escanear FOV
                        if (interactedOk)
                        {
                            if (target.countsAsSubgoal) subgoalsCompleted++;
                            navigator.InvalidateArea(target.transform.position, 4.0f);
                            Physics.SyncTransforms();
                            ScanFOV(pendingSpotted);
                        }

                        if (missionDone)
                        {
                            success = true;
                            termReason = "COMPLETED";
                            finished = true;
                            break;
                        }

                        if (hazardFail)
                        {
                            success = false;
                            termReason = "HAZARD_FAIL";
                            finished = true;
                            break;
                        }

                        if (!interactedOk)
                        {
                            pendingEvent = "INTERACTION_FAILED";
                            break;
                        }

                        // En un lote (INTERACT_BATCH): encadenamos automáticamente al 2º objetivo SOLO si el 1º fue un pickup
                        // (desapareció y no consumió inventario), para que Python no pierda registros de slots/switches.
                        bool canAutoChainNext = (qIdx + 1 < queue.Count) && target.disableOnSuccess && !target.consumesRequiredItems && !target.isDoorBarrier;
                        if (!canAutoChainNext)
                        {
                            pendingEvent = "INTERACTION_SUCCESS";
                            break;
                        }
                    }
                }
            }

            activePath.Clear();
            onFinished?.Invoke(new EpisodeExecutionResult
            {
                success = success,
                terminationReason = termReason,
                wallTimeS = Time.realtimeSinceStartup - episodeStartTime,
                distanceTraveledM = distanceTraveledM,
                subgoalsCompleted = subgoalsCompleted,
                subgoalsTotal = subgoalsTotal
            });
        }

        private PlanGoalRequestDTO BuildPlanGoalRequest(
            string agentId,
            string scenarioId,
            string mission,
            string eventType,
            string lastObs,
            string lastInteractedId,
            bool? lastSucceeded,
            List<EntityStateDTO> newlySpotted)
        {
            var req = new PlanGoalRequestDTO
            {
                agent_id = agentId,
                scenario_id = scenarioId,
                mission = mission,
                event_type = eventType,
                agent_position = new PositionXZDTO { x = transform.position.x, z = transform.position.z },
                inventory = new List<string>(inventory),
                last_observation = lastObs,
                last_interacted_id = lastInteractedId,
                has_interaction_result = lastSucceeded.HasValue,
                last_interaction_succeeded = lastSucceeded ?? false,
                newly_spotted = new List<EntityStateDTO>(newlySpotted),
                remembered_entities = new List<EntityStateDTO>()
            };

            foreach (string id in discoveredIds)
            {
                if (!entityMap.TryGetValue(id, out InteractableEntity ent)) continue;
                if (ent == null || !ent.gameObject.activeInHierarchy || !ent.isInteractable) continue;

                var path = navigator.FindPathToEntity(transform.position, ent, out float distM);
                bool reachable = (path != null);
                if (!reachable) distM = Vector3.Distance(transform.position, ent.transform.position);

                req.remembered_entities.Add(new EntityStateDTO
                {
                    id = ent.entityId,
                    type = ent.entityType,
                    description = ent.description,
                    x = ent.transform.position.x,
                    z = ent.transform.position.z,
                    distance_m = Mathf.Round(distM * 100f) / 100f,
                    is_reachable = reachable
                });
            }

            return req;
        }

        private IEnumerator PerformInitialScan(List<EntityStateDTO> spottedOut)
        {
            // 4 orientaciones de 90° rápidas para escanear el entorno visible sin caminar
            for (int i = 0; i < 4; i++)
            {
                ScanFOV(spottedOut);
                transform.Rotate(0f, 90f, 0f);
                yield return null;
            }
        }

        private bool ScanFOV(List<EntityStateDTO> newlySpottedOut)
        {
            Vector3 eyePos = transform.position + Vector3.up * 0.55f;
            Vector3 fwdXZ = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            navigator.MarkFOVInspected(eyePos, fwdXZ, viewDistance, fovAngle);

            bool foundAny = false;
            float halfFov = fovAngle * 0.5f;

            foreach (var ent in sceneEntities)
            {
                if (ent == null || !ent.gameObject.activeInHierarchy || !ent.isInteractable) continue;
                if (discoveredIds.Contains(ent.entityId)) continue;

                Collider col = ent.GetComponentInChildren<Collider>();
                Vector3 centerPt = new Vector3(ent.transform.position.x, eyePos.y, ent.transform.position.z);
                Vector3 closestPt = col != null ? col.ClosestPoint(eyePos) : centerPt;

                // Probamos tanto el punto más cercano como el centro real (evita oclusiones por cantos de pared en puertas anchas)
                Vector3[] probePoints = { closestPt, centerPt };
                bool visible = false;
                float bestDist = float.MaxValue;

                foreach (var pt in probePoints)
                {
                    Vector3 toPt = new Vector3(pt.x - eyePos.x, 0f, pt.z - eyePos.z);
                    float d = toPt.magnitude;
                    if (d > viewDistance) continue;
                    if (d > 0.2f && Vector3.Angle(fwdXZ, toPt.normalized) > halfFov) continue;

                    if (!navigator.IsRayBlockedByWallOrDoor(eyePos, toPt.normalized, Mathf.Max(0f, d - 0.15f), ent))
                    {
                        visible = true;
                        bestDist = Mathf.Min(bestDist, d);
                        break;
                    }
                }

                if (visible)
                {
                    discoveredIds.Add(ent.entityId);
                    var path = navigator.FindPathToEntity(transform.position, ent, out float pathDist);
                    bool reachable = (path != null);
                    if (!reachable) pathDist = bestDist;

                    newlySpottedOut.Add(new EntityStateDTO
                    {
                        id = ent.entityId,
                        type = ent.entityType,
                        description = ent.description,
                        x = ent.transform.position.x,
                        z = ent.transform.position.z,
                        distance_m = Mathf.Round(pathDist * 100f) / 100f,
                        is_reachable = reachable
                    });
                    foundAny = true;
                }
            }
            return foundAny;
        }

        private IEnumerator FollowPathXZ(
            List<Vector3> waypoints,
            List<EntityStateDTO> spottedOut,
            Action<bool> onComplete)
        {
            activePath = waypoints;
            float scanTimer = 0f;

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 target = new Vector3(waypoints[i].x, transform.position.y, waypoints[i].z);

                while (Vector3.Distance(transform.position, target) > 0.08f)
                {
                    Vector3 dir = target - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f)
                    {
                        Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRot, turnSpeed * Time.deltaTime);
                    }

                    Vector3 prevPos = transform.position;
                    transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
                    distanceTraveledM += Vector3.Distance(prevPos, transform.position);

                    scanTimer += Time.deltaTime;
                    if (scanTimer >= 0.08f)
                    {
                        scanTimer = 0f;
                        if (ScanFOV(spottedOut))
                        {
                            onComplete?.Invoke(true);
                            yield break;
                        }
                    }

                    yield return null;
                }
            }

            ScanFOV(spottedOut);
            onComplete?.Invoke(false);
        }

        private IEnumerator TurnTowardsXZ(Vector3 worldTarget)
        {
            Vector3 dir = worldTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) yield break;

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float elapsed = 0f;
            while (Quaternion.Angle(transform.rotation, targetRot) > 3f && elapsed < 0.6f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private void OnDrawGizmos()
        {
            if (!showGizmos) return;

            Vector3 origin = transform.position + Vector3.up * 0.55f;
            float halfFov = fovAngle * 0.5f;

            Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.7f);
            Vector3 leftRay = Quaternion.Euler(0f, -halfFov, 0f) * transform.forward * viewDistance;
            Vector3 rightRay = Quaternion.Euler(0f, halfFov, 0f) * transform.forward * viewDistance;
            Gizmos.DrawLine(origin, origin + leftRay);
            Gizmos.DrawLine(origin, origin + rightRay);

            if (!Application.isPlaying || navigator == null) return;

            // Ruta A* suavizada actual (verde brillante)
            if (activePath != null && activePath.Count > 0)
            {
                Gizmos.color = Color.green;
                Vector3 prev = transform.position + Vector3.up * 0.2f;
                foreach (var wp in activePath)
                {
                    Vector3 curr = new Vector3(wp.x, 0.2f, wp.z);
                    Gizmos.DrawLine(prev, curr);
                    Gizmos.DrawSphere(curr, 0.14f);
                    prev = curr;
                }
            }

            // Nodos inspeccionados (cian suave)
            Gizmos.color = new Color(0f, 0.85f, 1f, 0.16f);
            foreach (var n in navigator.InspectedNodes)
            {
                Vector3 p = navigator.GridToWorld(n);
                Gizmos.DrawCube(new Vector3(p.x, 0.04f, p.z), new Vector3(nodeSpacing * 0.85f, 0.04f, nodeSpacing * 0.85f));
            }

            // Esferas semánticas de entidades clasificadas
            foreach (var kvp in entityMap)
            {
                var ent = kvp.Value;
                if (ent == null || !ent.gameObject.activeInHierarchy) continue;

                if (hazardIds.Contains(ent.entityId)) Gizmos.color = Color.red;
                else if (uselessIds.Contains(ent.entityId)) Gizmos.color = Color.gray;
                else if (usefulIds.Contains(ent.entityId)) Gizmos.color = Color.magenta;
                else continue;

                Gizmos.DrawWireSphere(ent.transform.position + Vector3.up * 1.3f, 0.6f);
            }
        }
    }
}