using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public enum AgentOption
    {
        A0,
        A1a,
        A1b,
        A2,
        A3,
        A4,
        A5,
        A6,
        A7,
        A7_Lite,
        Custom
    }

    /// <summary>
    /// Orquestador para escenas personalizadas armadas manualmente en Unity con Prefabs.
    /// Detecta automáticamente las entidades y los límites navegables en XZ.
    /// </summary>
    public class CustomSceneRunner : MonoBehaviour
    {
        [Header("Conexión al Servidor Cognitivo")]
        public string serverBaseUrl = "http://127.0.0.1:8000";
        public string runId = "custom_sandbox_run";
        [TextArea(2, 3)]
        public string runNotes = "Prueba en escena personalizada armada con Prefabs.";

        [Header("Configuración del Experimento")]
        [Tooltip("Selecciona una variante registrada en el servidor o elige Custom para indicar otro ID.")]
        public AgentOption agentType = AgentOption.A2;
        [Tooltip("Usado únicamente si Agent Type está en Custom (por ejemplo, para nuevas variantes en Python).")]
        public string customAgentId = "";
        public string scenarioId = "Custom_01";
        [TextArea(2, 4)]
        public string mission = "Collect the Keycard, open the Locked_Door, and activate the Main_Console.";
        [Min(1)]
        public int consecutiveEpisodes = 1;
        public bool resetLongTermMemoryOnStart = true;

        [Header("Referencias de Escena")]
        [Tooltip("Si se deja vacío, busca automáticamente un CognitiveAgentXZ en la escena.")]
        public CognitiveAgentXZ agent;

        [Header("Límites Navegables XZ")]
        [Tooltip("Calcula automáticamente los límites usando los ObstacleWall de la escena.")]
        public bool autoDetectBounds = true;
        public Vector2 manualMinXZ = new Vector2(-12f, -10f);
        public Vector2 manualMaxXZ = new Vector2(12f, 10f);

        [Header("Cálculo Opcional de SPL (Secuencia Óptima)")]
        [Tooltip("Lista opcional de entityId en el orden óptimo para calcular L* y SPL.")]
        public List<string> optimalSequenceIds = new List<string>();

        private CognitiveApiClient apiClient;
        private Vector3 initialAgentPos;
        private Quaternion initialAgentRot;

        private void Start()
        {
            Application.runInBackground = true;
            apiClient = new CognitiveApiClient(serverBaseUrl);
            StartCoroutine(RunCustomEpisodes());
        }

        private string ResolveAgentId()
        {
            if (agentType == AgentOption.Custom)
                return string.IsNullOrWhiteSpace(customAgentId) ? "A0" : customAgentId.Trim();
            return agentType.ToString();
        }

        private IEnumerator RunCustomEpisodes()
        {
            yield return new WaitForSeconds(0.3f);

            string selectedAgentId = ResolveAgentId();

            if (agent == null)
                agent = FindAnyObjectByType<CognitiveAgentXZ>();

            if (agent == null)
            {
                Debug.LogError("[CustomSceneRunner] No se encontró ningún CognitiveAgentXZ en la escena.");
                yield break;
            }

            initialAgentPos = agent.transform.position;
            initialAgentRot = agent.transform.rotation;

            var entities = new List<InteractableEntity>(
                FindObjectsByType<InteractableEntity>(FindObjectsInactive.Include));

            if (entities.Count == 0)
            {
                Debug.LogError("[CustomSceneRunner] No se encontró ninguna InteractableEntity en la escena.");
                yield break;
            }

            foreach (var ent in entities)
                ent.CaptureInitialState();

            ComputeMapBounds(out Vector2 minXZ, out Vector2 maxXZ);

            bool runStarted = false;
            yield return StartCoroutine(apiClient.StartRun(runId, "custom", runNotes, false, (ok, _) => runStarted = ok));
            if (!runStarted)
            {
                Debug.LogError("[CustomSceneRunner] No se pudo conectar con el servidor Python en " + serverBaseUrl);
                yield break;
            }

            for (int ep = 1; ep <= consecutiveEpisodes; ep++)
            {
                agent.transform.SetPositionAndRotation(initialAgentPos, initialAgentRot);
                var gtRoles = new Dictionary<string, string>();
                foreach (var ent in entities)
                {
                    ent.ResetState();
                    if (!string.IsNullOrEmpty(ent.entityId))
                        gtRoles[ent.entityId] = ent.GroundTruthRoleString;
                }

                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();

                agent.PrepareNavigator(minXZ, maxXZ);
                float optimalDistM = ComputeOptimalDistance(entities);

                bool resetMem = (ep == 1 && resetLongTermMemoryOnStart);
                bool startedOk = false;
                yield return StartCoroutine(apiClient.StartEpisode(
                    selectedAgentId, scenarioId, 0, ep, mission, optimalDistM, resetMem, gtRoles,
                    ok => startedOk = ok));

                if (!startedOk)
                {
                    Debug.LogError("[CustomSceneRunner] Error al iniciar episodio en el servidor.");
                    yield break;
                }

                Debug.Log($"<color=cyan>[CustomScene] Iniciando {selectedAgentId} | {scenarioId} | Episodio {ep}/{consecutiveEpisodes}</color>");

                EpisodeExecutionResult result = null;
                yield return StartCoroutine(agent.RunEpisode(apiClient, selectedAgentId, scenarioId, mission, entities, res => result = res));

                var endReq = new EndEpisodeRequestDTO
                {
                    agent_id = selectedAgentId,
                    scenario_id = scenarioId,
                    seed = 0,
                    episode_index = ep,
                    success = result.success,
                    termination_reason = result.terminationReason,
                    wall_time_s = result.wallTimeS,
                    distance_traveled_m = result.distanceTraveledM,
                    optimal_distance_m = optimalDistM,
                    subgoals_completed = result.subgoalsCompleted,
                    subgoals_total = result.subgoalsTotal
                };

                yield return StartCoroutine(apiClient.EndEpisode(endReq, (ok, _) =>
                {
                    float spl = (result.success && optimalDistM > 0f)
                        ? optimalDistM / Mathf.Max(result.distanceTraveledM, optimalDistM)
                        : (result.success ? 1f : 0f);
                    string col = result.success ? "green" : "red";
                    Debug.Log($"<color={col}>[CustomScene FIN] Ep {ep} -> {result.terminationReason} | Dist={result.distanceTraveledM:F1}m | SPL={spl:F3}</color>");
                }));

                yield return new WaitForSeconds(0.25f);
            }
        }

        private void ComputeMapBounds(out Vector2 minXZ, out Vector2 maxXZ)
        {
            if (!autoDetectBounds)
            {
                minXZ = manualMinXZ;
                maxXZ = manualMaxXZ;
                return;
            }

            var walls = FindObjectsByType<ObstacleWall>();
            if (walls.Length == 0)
            {
                minXZ = manualMinXZ;
                maxXZ = manualMaxXZ;
                return;
            }

            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            foreach (var w in walls)
            {
                var col = w.GetComponentInChildren<Collider>();
                Bounds b = col != null ? col.bounds : new Bounds(w.transform.position, w.transform.localScale);
                minX = Mathf.Min(minX, b.min.x);
                maxX = Mathf.Max(maxX, b.max.x);
                minZ = Mathf.Min(minZ, b.min.z);
                maxZ = Mathf.Max(maxZ, b.max.z);
            }

            minXZ = new Vector2(minX + 0.5f, minZ + 0.5f);
            maxXZ = new Vector2(maxX - 0.5f, maxZ - 0.5f);
        }

        private float ComputeOptimalDistance(List<InteractableEntity> entities)
        {
            if (optimalSequenceIds == null || optimalSequenceIds.Count == 0) return 0f;

            var map = new Dictionary<string, InteractableEntity>();
            foreach (var e in entities) map[e.entityId] = e;

            Vector3 cursor = new Vector3(initialAgentPos.x, 0f, initialAgentPos.z);
            float totalOpt = 0f;

            foreach (string id in optimalSequenceIds)
            {
                if (!map.TryGetValue(id, out InteractableEntity target)) continue;
                var path = agent.Navigator.FindPathToEntity(cursor, target, out float segLen, ignoreDoorBarriers: true);
                if (path != null && path.Count > 0)
                {
                    totalOpt += segLen;
                    cursor = path[path.Count - 1];
                }
                else
                {
                    Vector3 tPos = new Vector3(target.transform.position.x, 0f, target.transform.position.z);
                    totalOpt += Vector3.Distance(cursor, tPos);
                    cursor = tPos;
                }
            }

            return Mathf.Round(totalOpt * 100f) / 100f;
        }
    }
}