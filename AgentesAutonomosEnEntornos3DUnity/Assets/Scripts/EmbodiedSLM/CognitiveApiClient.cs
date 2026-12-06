// Contratos JSON exactos con FastAPI + Cliente HTTP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace EmbodiedSLM
{
    [Serializable]
    public class PositionXZDTO
    {
        public float x;
        public float z;
    }

    [Serializable]
    public class StartRunResponseDTO
    {
        public string run_id;
        public bool resumed;
        public int completed_count;
        public List<string> completed_keys = new List<string>();
    }

    [Serializable]
    public class EntityStateDTO
    {
        public string id;
        public string type;
        public string description;
        public float x;
        public float z;
        public float distance_m;
        public bool is_reachable;
    }

    [Serializable]
    public class PlanGoalRequestDTO
    {
        public string agent_id;
        public string scenario_id;
        public string mission;
        public string event_type;
        public PositionXZDTO agent_position;
        public List<string> inventory = new List<string>();
        public string last_observation;
        public string last_interacted_id;
        public bool has_interaction_result;
        public bool last_interaction_succeeded;
        public List<EntityStateDTO> newly_spotted = new List<EntityStateDTO>();
        public List<EntityStateDTO> remembered_entities = new List<EntityStateDTO>();
    }

    [Serializable]
    public class DecisionTelemetryDTO
    {
        public int tokens_q1;
        public int tokens_precond;
        public int tokens_q2;
        public int tokens_total;
        public int calls_q1;
        public int calls_precond;
        public int calls_q2;
        public float latency_s;
        public float confidence_q2;
        public string applied_rule;
        public bool used_batch;
    }

    [Serializable]
    public class PlanGoalResponseDTO
    {
        public string directive;
        public string target_id;
        public List<string> target_queue = new List<string>();
        public string target_type;
        public List<string> useful_ids = new List<string>();
        public List<string> useless_ids = new List<string>();
        public List<string> hazard_ids = new List<string>();
        public string thought;
        public DecisionTelemetryDTO telemetry;
    }

    [Serializable]
    public class EndEpisodeRequestDTO
    {
        public string agent_id;
        public string scenario_id;
        public int seed;
        public int episode_index;
        public bool success;
        public string termination_reason;
        public float wall_time_s;
        public float distance_traveled_m;
        public float optimal_distance_m;
        public int subgoals_completed;
        public int subgoals_total;
    }

    public class CognitiveApiClient
    {
        private readonly string baseUrl;

        public CognitiveApiClient(string baseUrl = "http://127.0.0.1:8000")
        {
            this.baseUrl = baseUrl.TrimEnd('/');
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\n", "\\n")
                    .Replace("\r", "\\r");
        }

        public IEnumerator StartRun(
            string runId,
            string phase,
            string notes,
            bool resume,
            Action<bool, StartRunResponseDTO> onComplete)
        {
            string json = string.Format(
                "{{\"run_id\":\"{0}\",\"phase\":\"{1}\",\"notes\":\"{2}\",\"resume\":{3}}}",
                EscapeJson(runId),
                EscapeJson(phase),
                EscapeJson(notes),
                resume ? "true" : "false");

            yield return PostJson($"{baseUrl}/start_run", json, (ok, body) =>
            {
                if (ok && !string.IsNullOrEmpty(body))
                {
                    try
                    {
                        var parsed = JsonUtility.FromJson<StartRunResponseDTO>(body);
                        onComplete?.Invoke(true, parsed);
                        return;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[CognitiveApiClient] Error parseando StartRunResponse: {ex.Message}");
                    }
                }
                onComplete?.Invoke(false, null);
            });
        }

        public IEnumerator StartEpisode(
            string agentId,
            string scenarioId,
            int seed,
            int episodeIndex,
            string mission,
            float optimalDistanceM,
            bool resetLongTermMemory,
            Dictionary<string, string> groundTruthRoles,
            Action<bool> onComplete)
        {
            // Serialización manual para soportar ground_truth_roles (Dictionary no soportado por JsonUtility)
            var sb = new StringBuilder();
            sb.Append("{");
            sb.AppendFormat("\"agent_id\":\"{0}\",", EscapeJson(agentId));
            sb.AppendFormat("\"scenario_id\":\"{0}\",", EscapeJson(scenarioId));
            sb.AppendFormat("\"seed\":{0},", seed);
            sb.AppendFormat("\"episode_index\":{0},", episodeIndex);
            sb.AppendFormat("\"mission\":\"{0}\",", EscapeJson(mission));
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "\"optimal_distance_m\":{0:F3},", optimalDistanceM);
            sb.AppendFormat("\"reset_long_term_memory\":{0},", resetLongTermMemory ? "true" : "false");
            sb.Append("\"ground_truth_roles\":{");

            int idx = 0;
            if (groundTruthRoles != null)
            {
                foreach (var kvp in groundTruthRoles)
                {
                    if (idx > 0) sb.Append(",");
                    sb.AppendFormat("\"{0}\":\"{1}\"", EscapeJson(kvp.Key), EscapeJson(kvp.Value));
                    idx++;
                }
            }
            sb.Append("}}");

            yield return PostJson($"{baseUrl}/start_episode", sb.ToString(), (ok, _) => onComplete?.Invoke(ok));
        }

        public IEnumerator PlanGoal(PlanGoalRequestDTO req, Action<PlanGoalResponseDTO> onResponse)
        {
            // Construimos el payload respetando last_interaction_succeeded como null cuando no aplica
            string raw = JsonUtility.ToJson(req);
            if (!req.has_interaction_result)
            {
                raw = raw.Replace("\"last_interaction_succeeded\":false", "\"last_interaction_succeeded\":null")
                         .Replace("\"last_interaction_succeeded\":true", "\"last_interaction_succeeded\":null");
            }

            yield return PostJson($"{baseUrl}/plan_goal", raw, (ok, body) =>
            {
                if (ok && !string.IsNullOrEmpty(body))
                {
                    try
                    {
                        var parsed = JsonUtility.FromJson<PlanGoalResponseDTO>(body);
                        onResponse?.Invoke(parsed);
                        return;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[CognitiveApiClient] Error parseando PlanGoalResponse: {ex.Message}\n{body}");
                    }
                }
                onResponse?.Invoke(null);
            });
        }

        public IEnumerator EndEpisode(EndEpisodeRequestDTO req, Action<bool, string> onComplete)
        {
            string json = JsonUtility.ToJson(req);
            yield return PostJson($"{baseUrl}/end_episode", json, onComplete);
        }

        private IEnumerator PostJson(string url, string jsonBody, Action<bool, string> callback)
        {
            using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 120;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    callback?.Invoke(true, request.downloadHandler.text);
                }
                else
                {
                    Debug.LogError($"[CognitiveApiClient] POST {url} falló: {request.error} | {request.downloadHandler?.text}");
                    callback?.Invoke(false, null);
                }
            }
        }
    }
}
