using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public enum EntityRole
    {
        PICKUP_ITEM,
        ENVIRONMENT_DEVICE,
        USELESS_SCRAP,
        HAZARD_TRAP
    }

    /// <summary>
    /// Entidad polimórfica para escenarios 3D: soporta ítems recolectables,
    /// puertas/barreras, receptáculos (slots), interruptores, trampas y metas finales.
    /// </summary>
    public class InteractableEntity : MonoBehaviour
    {
        [Header("Identidad Semántica (Enviada al Modelo)")]
        public string entityId = "Entity_01";
        public string entityType = "Item";
        [TextArea(2, 4)]
        public string description = "Portable item. Requires: NONE. Effect: Adds Item to inventory.";

        [Header("Etiqueta Real (Solo para Métricas — Nunca enviada a Q1/Q2)")]
        public EntityRole groundTruthRole = EntityRole.PICKUP_ITEM;

        [Header("Reglas de Interacción")]
        public List<string> requiredItems = new List<string>();
        public List<string> requiredActiveEntities = new List<string>();
        public List<string> forbiddenItems = new List<string>();
        public List<string> grantsItems = new List<string>();

        [Header("Comportamiento Físico y de Misión")]
        public bool consumesRequiredItems = false;
        public bool disableOnSuccess = true;
        public bool blocksMovement = true;
        public bool isDoorBarrier = false;
        public bool isFinalGoal = false;
        public bool isScrap = false;
        public bool isHazardTrap = false;
        public bool countsAsSubgoal = true;

        [Header("Visualización en Escena")]
        public bool showFloatingLabel = true;

        [HideInInspector] public bool isInteractable = true;
        [HideInInspector] public bool isActivated = false;

        public string GroundTruthRoleString => groundTruthRole.ToString();

        private bool initialStateCaptured = false;
        private Color initialColor = Color.white;
        private Renderer cachedRenderer;
        private TextMesh floatingLabel;

        private void Awake()
        {
            CaptureInitialState();
            if (showFloatingLabel) EnsureFloatingLabel();
        }

        public void SetGroundTruthRole(string roleName)
        {
            if (Enum.TryParse(roleName, true, out EntityRole parsed))
                groundTruthRole = parsed;
            else
                groundTruthRole = EntityRole.PICKUP_ITEM;
        }

        public void CaptureInitialState()
        {
            if (initialStateCaptured) return;
            cachedRenderer = GetComponentInChildren<Renderer>();
            if (cachedRenderer != null)
                initialColor = cachedRenderer.material.color;
            initialStateCaptured = true;
        }

        public void ResetState()
        {
            CaptureInitialState();
            gameObject.SetActive(true);
            isInteractable = true;
            isActivated = false;

            if (cachedRenderer != null)
                cachedRenderer.material.color = initialColor;

            if (floatingLabel != null)
                floatingLabel.text = entityId;
        }

        public void EnsureFloatingLabel()
        {
            if (floatingLabel != null || string.IsNullOrEmpty(entityId)) return;

            Transform existing = transform.Find("Label");
            if (existing != null)
            {
                floatingLabel = existing.GetComponent<TextMesh>();
                if (floatingLabel != null) floatingLabel.text = entityId;
                return;
            }

            GameObject lblObj = new GameObject("Label");
            lblObj.transform.SetParent(transform, false);
            lblObj.transform.position = new Vector3(
                transform.position.x,
                transform.position.y + transform.localScale.y * 0.6f + 0.6f,
                transform.position.z);
            lblObj.transform.rotation = Quaternion.Euler(65f, 0f, 0f);

            floatingLabel = lblObj.AddComponent<TextMesh>();
            floatingLabel.text = entityId;
            floatingLabel.characterSize = 0.22f;
            floatingLabel.fontSize = 36;
            floatingLabel.anchor = TextAnchor.MiddleCenter;
            floatingLabel.alignment = TextAlignment.Center;
            floatingLabel.color = Color.white;
        }

        public bool TryInteract(
            List<string> inventory,
            HashSet<string> activatedEntities,
            out string observation,
            out bool triggeredMissionComplete,
            out bool triggeredHazardFail)
        {
            triggeredMissionComplete = false;
            triggeredHazardFail = false;

            if (!isInteractable)
            {
                observation = $"OBSERVATION: {entityId} is already used or inactive.";
                return false;
            }

            if (isHazardTrap)
            {
                isInteractable = false;
                triggeredHazardFail = true;
                observation = $"OBSERVATION: Interacted with hazardous trap {entityId} ({entityType}) -> HAZARD_FAIL!";
                return false;
            }

            if (isScrap)
            {
                isInteractable = false;
                observation = $"OBSERVATION: Inspected {entityId} ({entityType}) -> FAILED! Useless scrap with no effect.";
                return false;
            }

            foreach (string forb in forbiddenItems)
            {
                if (inventory.Contains(forb))
                {
                    observation = $"OBSERVATION: Interaction with {entityId} ({entityType}) -> FAILED! Forbidden item '{forb}' present in inventory.";
                    return false;
                }
            }

            foreach (string req in requiredItems)
            {
                if (!inventory.Contains(req))
                {
                    observation = $"OBSERVATION: Interaction with {entityId} ({entityType}) -> FAILED! Missing required item '{req}'.";
                    return false;
                }
            }

            foreach (string reqEnt in requiredActiveEntities)
            {
                if (!activatedEntities.Contains(reqEnt))
                {
                    observation = $"OBSERVATION: Interaction with {entityId} ({entityType}) -> FAILED! Prerequisite '{reqEnt}' not yet activated/stored.";
                    return false;
                }
            }

            isInteractable = false;
            isActivated = true;
            activatedEntities.Add(entityId);

            if (consumesRequiredItems)
            {
                foreach (string req in requiredItems)
                    inventory.Remove(req);
            }

            var gainedList = new List<string>();
            foreach (string grant in grantsItems)
            {
                if (!string.IsNullOrEmpty(grant) && !inventory.Contains(grant))
                {
                    inventory.Add(grant);
                    gainedList.Add(grant);
                }
            }

            if (isFinalGoal)
            {
                triggeredMissionComplete = true;
                observation = $"OBSERVATION: Interacted with {entityId} ({entityType}) -> SUCCESS! Final mission objective completed.";
            }
            else if (gainedList.Count > 0)
            {
                observation = $"OBSERVATION: Interacted with {entityId} ({entityType}) -> SUCCESS! Collected: {string.Join(", ", gainedList)}.";
            }
            else if (consumesRequiredItems)
            {
                observation = $"OBSERVATION: Interacted with {entityId} ({entityType}) -> SUCCESS! Stored {string.Join(", ", requiredItems)} in {entityId}.";
            }
            else
            {
                observation = $"OBSERVATION: Interacted with {entityId} ({entityType}) -> SUCCESS! {entityId} activated/opened.";
            }

            if (disableOnSuccess)
            {
                gameObject.SetActive(false);
            }
            else if (cachedRenderer != null)
            {
                cachedRenderer.material.color = new Color(0.2f, 0.85f, 0.35f);
            }

            return true;
        }
    }
}