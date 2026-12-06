// Constructor de escenas 3D y orquestador de la matriz completa
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public class ProceduralExperimentRunner : MonoBehaviour
    {
        public enum ExperimentPreset
        {
            DevCalibration_Seed0,         // Fase 1: A0..A6 en E1..E10, solo seed 0
            ValidationBlind_Full,         // Fase 2: A0..A6 en E1..E10 + V1..V4, semillas ciegas 10, 11, 12
            Custom                        // Usa exactamente las listas configuradas en el Inspector
        }

        [Header("Conexión al Servidor Python")]
        public string serverBaseUrl = "http://127.0.0.1:8000";

        [Header("Registro Versionado de la Corrida")]
        public ExperimentPreset preset = ExperimentPreset.DevCalibration_Seed0;
        public string runId = "dev_r1_calib";
        [TextArea(2, 4)]
        public string runNotes = "Fix 1 (affirmative negative-exclusion) + Fix 2 (A3/A6 safety & noun isolation). Full A0-A6 sweep on seed 0.";
        [Tooltip("Si es true y runId ya existe, retoma exactamente desde los episodios faltantes.")]
        public bool resumeExistingRun = false;

        [Header("Matriz Experimental (Completa por Defecto)")]
        public List<string> agentsToTest = new List<string>
            { "A0", "A1a", "A1b", "A2", "A3", "A4", "A5", "A6" };

        public List<string> scenariosToTest = new List<string>
            { "E1", "E2", "E3", "E4", "E5", "E6", "E7", "E8", "E9", "E10" };

        public List<int> seedsToTest = new List<int> { 0, 1, 2 };

        [Header("Episodios Consecutivos en E9 (Curva de Aprendizaje)")]
        public int e9ConsecutiveEpisodes = 4;

        [Header("Velocidad de Simulación")]
        [Tooltip("Sube moveSpeed del agente para acelerar corridas masivas sin afectar métricas de distancia o cognición.")]
        public float agentMoveSpeed = 12f;
        public float episodeTimeoutS = 240f;
        public bool createOverheadCamera = true;

        private CognitiveApiClient apiClient;
        private GameObject activeSceneRoot;
        private Camera overheadCam;

        private void Start()
        {
            Application.runInBackground = true;
            apiClient = new CognitiveApiClient(serverBaseUrl);

            if (createOverheadCamera) SetupCamera();
            StartCoroutine(RunExperimentMatrix());
        }

        private void SetupCamera()
        {
            overheadCam = Camera.main;
            if (overheadCam == null)
            {
                var camObj = new GameObject("OverheadCamera");
                overheadCam = camObj.AddComponent<Camera>();
                camObj.tag = "MainCamera";
            }
            overheadCam.transform.position = new Vector3(0f, 34f, -14f);
            overheadCam.transform.rotation = Quaternion.Euler(68f, 0f, 0f);
            overheadCam.clearFlags = CameraClearFlags.SolidColor;
            overheadCam.backgroundColor = new Color(0.11f, 0.13f, 0.17f);
        }
        private void ApplyPresetIfNeeded()
        {
            if (preset == ExperimentPreset.DevCalibration_Seed0)
            {
                agentsToTest = new List<string> { "A0", "A1a", "A1b", "A2", "A3", "A4", "A5", "A6" };
                scenariosToTest = new List<string>(ScenarioCatalog.AllScenarioIds);
                seedsToTest = new List<int> { 0 };
            }
            else if (preset == ExperimentPreset.ValidationBlind_Full)
            {
                agentsToTest = new List<string> { "A0", "A1a", "A1b", "A2", "A3", "A4", "A5", "A6" };
                scenariosToTest = new List<string>(ScenarioCatalog.AllScenarioIds);
                scenariosToTest.AddRange(ScenarioCatalog.ValidationScenarioIds);
                seedsToTest = new List<int> { 10, 11, 12 };
            }
        }

        private IEnumerator RunExperimentMatrix()
        {
            yield return new WaitForSeconds(0.5f);
            ApplyPresetIfNeeded();

            string phase = (preset == ExperimentPreset.ValidationBlind_Full) ? "validation_blind" : "dev";
            bool runStarted = false;
            StartRunResponseDTO runInfo = null;

            yield return StartCoroutine(apiClient.StartRun(runId, phase, runNotes, resumeExistingRun, (ok, info) =>
            {
                runStarted = ok;
                runInfo = info;
            }));

            if (!runStarted)
            {
                Debug.LogError("[EXPERIMENT] No se pudo inicializar /start_run en el servidor Python.");
                yield break;
            }

            var completedKeys = new HashSet<string>();
            if (runInfo != null && runInfo.completed_keys != null)
            {
                foreach (var k in runInfo.completed_keys)
                    completedKeys.Add(k);
            }

            int totalPlanned = CalculateTotalRuns();
            int currentRun = 0;

            Debug.Log($"<color=cyan><b>[EXPERIMENT]</b> Run='{runId}' ({phase}) | Resumed={runInfo?.resumed} | Ya completados={completedKeys.Count}/{totalPlanned}</color>");

            foreach (string agentId in agentsToTest)
            {
                bool firstRunForAgent = true;

                foreach (string scenarioId in scenariosToTest)
                {
                    bool isLearningScenario = scenarioId == "E9" || scenarioId == "V4";
                    int episodesPerSeed = isLearningScenario ? Mathf.Max(1, e9ConsecutiveEpisodes) : 1;

                    foreach (int seed in seedsToTest)
                    {
                        for (int epIdx = 1; epIdx <= episodesPerSeed; epIdx++)
                        {
                            currentRun++;
                            string episodeKey = $"{agentId}|{scenarioId}|{seed}|{epIdx}";

                            if (completedKeys.Contains(episodeKey))
                            {
                                continue;
                            }

                            bool resetMemory = firstRunForAgent || (isLearningScenario && epIdx == 1);
                            firstRunForAgent = false;

                            Debug.Log($"<color=white>=== [{currentRun}/{totalPlanned}] Agent={agentId} | Scenario={scenarioId} | Seed={seed} | Ep={epIdx} ===</color>");

                            yield return StartCoroutine(ExecuteSingleEpisode(agentId, scenarioId, seed, epIdx, resetMemory));
                            yield return new WaitForSeconds(0.15f);
                        }
                    }
                }
            }

            Debug.Log($"<color=green><b>[EXPERIMENT COMPLETADO]</b> Resultados completos guardados en results/runs/{runId}/</color>");
        }

        private int CalculateTotalRuns()
        {
            int perAgent = 0;
            foreach (var sc in scenariosToTest)
                perAgent += seedsToTest.Count * (sc == "E9" || sc == "V4" ? Mathf.Max(1, e9ConsecutiveEpisodes) : 1);
            return perAgent * agentsToTest.Count;
        }

        private IEnumerator ExecuteSingleEpisode(
            string agentId,
            string scenarioId,
            int seed,
            int episodeIndex,
            bool resetMemory)
        {
            // 1. Limpiar escena previa y sincronizar físicas
            if (activeSceneRoot != null)
            {
                Destroy(activeSceneRoot);
                activeSceneRoot = null;
            }
            yield return null;
            yield return new WaitForFixedUpdate();

            // 2. Construir escenario procedural determinista
            ScenarioBlueprint bp = ScenarioCatalog.Build(scenarioId, seed);
            BuildSceneFromBlueprint(bp, out CognitiveAgentXZ agent, out List<InteractableEntity> entities, out Dictionary<string, string> gtRoles);

            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            // 3. Calcular distancia óptima teórica L* sobre XZ con el mismo A* (puertas consideradas transitables)
            float optimalDistanceM = ComputeOptimalDistanceXZ(agent, bp, entities);

            // 4. Notificar /start_episode al servidor Python
            bool startedOk = false;
            yield return StartCoroutine(apiClient.StartEpisode(
                agentId, scenarioId, seed, episodeIndex,
                bp.mission, optimalDistanceM, resetMemory, gtRoles,
                ok => startedOk = ok));

            if (!startedOk)
            {
                Debug.LogError($"[Runner] No se pudo iniciar episodio en servidor Python ({agentId}/{scenarioId}). Abortando corrida.");
                yield break;
            }

            // 5. Ejecutar agente hasta completar o alcanzar condición de término
            EpisodeExecutionResult result = null;
            yield return StartCoroutine(agent.RunEpisode(apiClient, agentId, scenarioId, bp.mission, entities, res => result = res));

            // 6. Enviar /end_episode con métricas completas
            var endReq = new EndEpisodeRequestDTO
            {
                agent_id = agentId,
                scenario_id = scenarioId,
                seed = seed,
                episode_index = episodeIndex,
                success = result.success,
                termination_reason = result.terminationReason,
                wall_time_s = result.wallTimeS,
                distance_traveled_m = result.distanceTraveledM,
                optimal_distance_m = optimalDistanceM,
                subgoals_completed = result.subgoalsCompleted,
                subgoals_total = result.subgoalsTotal
            };

            yield return StartCoroutine(apiClient.EndEpisode(endReq, (ok, body) =>
            {
                float spl = (result.success && optimalDistanceM > 0f)
                    ? optimalDistanceM / Mathf.Max(result.distanceTraveledM, optimalDistanceM)
                    : 0f;

                string col = result.success ? "green" : "red";
                Debug.Log($"<color={col}>[FIN] {agentId} | {scenarioId} s{seed} e{episodeIndex} -> {result.terminationReason} | Dist={result.distanceTraveledM:F1}m / Opt={optimalDistanceM:F1}m | SPL={spl:F3}</color>");
            }));
        }

        private void BuildSceneFromBlueprint(
            ScenarioBlueprint bp,
            out CognitiveAgentXZ agent,
            out List<InteractableEntity> entities,
            out Dictionary<string, string> gtRoles)
        {
            activeSceneRoot = new GameObject($"Map_{bp.scenarioId}");
            entities = new List<InteractableEntity>();
            gtRoles = new Dictionary<string, string>();

            // Suelo plano XZ (sin collider de obstáculo; solo referencia visual)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor_XZ";
            floor.transform.SetParent(activeSceneRoot.transform);
            floor.transform.position = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(bp.halfWidth * 2f + 1f, 0.5f, bp.halfDepth * 2f + 1f);
            Destroy(floor.GetComponent<Collider>());
            floor.GetComponent<Renderer>().material.color = new Color(0.22f, 0.25f, 0.30f);

            // 4 muros perimetrales automáticos
            float wallH = 2.5f;
            SpawnWall(activeSceneRoot.transform, "Wall_North", new Vector3(0f, wallH * 0.5f, bp.halfDepth + 0.5f), new Vector3(bp.halfWidth * 2f + 2f, wallH, 1f));
            SpawnWall(activeSceneRoot.transform, "Wall_South", new Vector3(0f, wallH * 0.5f, -bp.halfDepth - 0.5f), new Vector3(bp.halfWidth * 2f + 2f, wallH, 1f));
            SpawnWall(activeSceneRoot.transform, "Wall_East", new Vector3(bp.halfWidth + 0.5f, wallH * 0.5f, 0f), new Vector3(1f, wallH, bp.halfDepth * 2f + 2f));
            SpawnWall(activeSceneRoot.transform, "Wall_West", new Vector3(-bp.halfWidth - 0.5f, wallH * 0.5f, 0f), new Vector3(1f, wallH, bp.halfDepth * 2f + 2f));

            // Muros internos del blueprint
            for (int i = 0; i < bp.walls.Count; i++)
                SpawnWall(activeSceneRoot.transform, $"InnerWall_{i}", bp.walls[i].center, bp.walls[i].size);

            // Entidades
            foreach (var spec in bp.entities)
            {
                PrimitiveType shape = spec.groundTruthRole == "PICKUP_ITEM" ? PrimitiveType.Sphere
                    : (spec.isHazardTrap ? PrimitiveType.Cylinder : PrimitiveType.Cube);

                GameObject obj = GameObject.CreatePrimitive(shape);
                obj.name = spec.id;
                obj.transform.SetParent(activeSceneRoot.transform);
                obj.transform.position = new Vector3(spec.posXZ.x, spec.scale.y * 0.5f, spec.posXZ.y);
                obj.transform.localScale = spec.scale;
                obj.GetComponent<Renderer>().material.color = spec.color;

                var ent = obj.AddComponent<InteractableEntity>();
                ent.entityId = spec.id;
                ent.entityType = spec.type;
                ent.description = spec.description;
                ent.SetGroundTruthRole(spec.groundTruthRole);
                ent.requiredItems = new List<string>(spec.requiredItems);
                ent.requiredActiveEntities = new List<string>(spec.requiredActiveEntities);
                ent.forbiddenItems = new List<string>(spec.forbiddenItems);
                ent.grantsItems = new List<string>(spec.grantsItems);
                ent.consumesRequiredItems = spec.consumesRequiredItems;
                ent.disableOnSuccess = spec.disableOnSuccess;
                ent.blocksMovement = spec.blocksMovement;
                ent.isDoorBarrier = spec.isDoorBarrier;
                ent.isFinalGoal = spec.isFinalGoal;
                ent.isScrap = spec.isScrap;
                ent.isHazardTrap = spec.isHazardTrap;
                ent.countsAsSubgoal = spec.countsAsSubgoal;

                ent.ResetState();

                entities.Add(ent);
                gtRoles[ent.entityId] = ent.GroundTruthRoleString;
            }

            // Agente (cápsula en capa Ignore Raycast = 2 para no auto-colisionarse)
            GameObject agentObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            agentObj.name = "CognitiveAgent_XZ";
            agentObj.layer = 2;
            agentObj.transform.SetParent(activeSceneRoot.transform);
            agentObj.transform.position = new Vector3(bp.agentSpawnXZ.x, 0.9f, bp.agentSpawnXZ.y);
            agentObj.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            Destroy(agentObj.GetComponent<Collider>());
            agentObj.GetComponent<Renderer>().material.color = Color.white;

            // Visor frontal para ver claramente hacia dónde mira
            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.transform.SetParent(agentObj.transform);
            visor.transform.localPosition = new Vector3(0f, 0.35f, 0.45f);
            visor.transform.localScale = new Vector3(0.55f, 0.2f, 0.25f);
            Destroy(visor.GetComponent<Collider>());
            visor.GetComponent<Renderer>().material.color = Color.black;

            agent = agentObj.AddComponent<CognitiveAgentXZ>();
            agent.moveSpeed = agentMoveSpeed;
            agent.episodeTimeoutS = episodeTimeoutS;
            agent.PrepareNavigator(
                new Vector2(-bp.halfWidth + 0.5f, -bp.halfDepth + 0.5f),
                new Vector2(bp.halfWidth - 0.5f, bp.halfDepth - 0.5f));
        }

        private void SpawnWall(Transform parent, string wallName, Vector3 center, Vector3 size)
        {
            GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = wallName;
            w.transform.SetParent(parent);
            w.transform.position = center;
            w.transform.localScale = size;
            w.AddComponent<ObstacleWall>();
            w.GetComponent<Renderer>().material.color = new Color(0.35f, 0.38f, 0.44f);
        }

        private void AddFloatingLabel(Transform parent, string text, float yOffset)
        {
            GameObject lblObj = new GameObject("Label");
            lblObj.transform.SetParent(parent, false);
            lblObj.transform.position = new Vector3(parent.position.x, yOffset, parent.position.z);
            lblObj.transform.rotation = Quaternion.Euler(65f, 0f, 0f);

            var tm = lblObj.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 0.22f;
            tm.fontSize = 36;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
        }

        private float ComputeOptimalDistanceXZ(
            CognitiveAgentXZ agent,
            ScenarioBlueprint bp,
            List<InteractableEntity> entities)
        {
            if (bp.optimalSequenceIds == null || bp.optimalSequenceIds.Count == 0) return 0f;

            var map = new Dictionary<string, InteractableEntity>();
            foreach (var e in entities) map[e.entityId] = e;

            Vector3 cursor = new Vector3(bp.agentSpawnXZ.x, 0f, bp.agentSpawnXZ.y);
            float totalOpt = 0f;

            foreach (string id in bp.optimalSequenceIds)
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
                    totalOpt += Vector3.Distance(cursor, new Vector3(target.transform.position.x, 0f, target.transform.position.z));
                    cursor = new Vector3(target.transform.position.x, 0f, target.transform.position.z);
                }
            }

            return Mathf.Round(totalOpt * 100f) / 100f;
        }
    }
}