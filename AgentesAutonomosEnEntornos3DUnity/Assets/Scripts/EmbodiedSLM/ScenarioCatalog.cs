// Definición procedural y determinista de los 10 escenarios (E1-E10)
using System.Collections.Generic;
using UnityEngine;

namespace EmbodiedSLM
{
    public class WallSpec
    {
        public Vector3 center;
        public Vector3 size;
        public WallSpec(float cx, float cz, float sx, float sz, float height = 2.5f)
        {
            center = new Vector3(cx, height * 0.5f, cz);
            size = new Vector3(sx, height, sz);
        }
    }

    public class EntitySpec
    {
        public string id;
        public string type;
        public string description;
        public string groundTruthRole = "PICKUP_ITEM";
        public Vector2 posXZ;
        public Vector3 scale = new Vector3(0.9f, 0.9f, 0.9f);
        public Color color = Color.cyan;

        public List<string> requiredItems = new List<string>();
        public List<string> requiredActiveEntities = new List<string>();
        public List<string> forbiddenItems = new List<string>();
        public List<string> grantsItems = new List<string>();

        public bool consumesRequiredItems = false;
        public bool disableOnSuccess = true;
        public bool blocksMovement = true;
        public bool isDoorBarrier = false;
        public bool isFinalGoal = false;
        public bool isScrap = false;
        public bool isHazardTrap = false;
        public bool countsAsSubgoal = true;
    }

    public class ScenarioBlueprint
    {
        public string scenarioId;
        public string mission;
        public float halfWidth;
        public float halfDepth;
        public Vector2 agentSpawnXZ;
        public List<WallSpec> walls = new List<WallSpec>();
        public List<EntitySpec> entities = new List<EntitySpec>();
        public List<string> optimalSequenceIds = new List<string>();
    }

    public static class ScenarioCatalog
    {
        public static readonly string[] AllScenarioIds =
            { "E1", "E2", "E3", "E4", "E5", "E6", "E7", "E8", "E9", "E10" };
        public static readonly string[] ValidationScenarioIds = { "V1", "V2", "V3", "V4" };

        public static ScenarioBlueprint Build(string scenarioId, int seed)
        {
            var rng = new System.Random(seed * 997 + scenarioId.GetHashCode());
            // Transformación determinista por semilla (espejo en X / Z + leve jitter)
            float mx = (seed % 2 == 1) ? -1f : 1f;
            float mz = ((seed / 2) % 2 == 1) ? -1f : 1f;

            Vector2 J(float x, float z, float jitter = 0.6f)
            {
                float jx = (float)(rng.NextDouble() * 2.0 - 1.0) * jitter;
                float jz = (float)(rng.NextDouble() * 2.0 - 1.0) * jitter;
                return new Vector2(x * mx + jx, z * mz + jz);
            }

            Vector2 P(float x, float z) => new Vector2(x * mx, z * mz);

            switch (scenarioId)
            {
                case "E1": return BuildE1(mx, mz, J, P);
                case "E2": return BuildE2(mx, mz, J, P);
                case "E3": return BuildE3(mx, mz, J, P);
                case "E4": return BuildE4(mx, mz, J, P);
                case "E5": return BuildE5(mx, mz, J, P);
                case "E6": return BuildE6(mx, mz, J, P);
                case "E7": return BuildE7(mx, mz, J, P);
                case "E8": return BuildE8(mx, mz, J, P);
                case "E9": return BuildE9(mx, mz, J, P);
                case "E10": return BuildE10(mx, mz, J, P);
                case "V1": return BuildV1(mx, mz, J, P);
                case "V2": return BuildV2(mx, mz, J, P);
                case "V3": return BuildV3(mx, mz, J, P);
                case "V4": return BuildV4(mx, mz, J, P);
                default: return BuildE1(mx, mz, J, P);
            }
        }

        private static EntitySpec Pickup(string id, string type, string desc, Vector2 pos, string grantItem, Color col)
        {
            return new EntitySpec
            {
                id = id,
                type = type,
                description = desc,
                groundTruthRole = "PICKUP_ITEM",
                posXZ = pos,
                scale = new Vector3(0.75f, 0.75f, 0.75f),
                color = col,
                grantsItems = new List<string> { grantItem },
                disableOnSuccess = true,
                blocksMovement = true,
                countsAsSubgoal = true
            };
        }

        private static EntitySpec Device(
            string id, string type, string desc, Vector2 pos, Color col,
            List<string> reqItems = null, List<string> reqAct = null,
            List<string> grants = null, List<string> forbidden = null,
            bool consumes = false, bool disable = false, bool isFinal = false)
        {
            return new EntitySpec
            {
                id = id,
                type = type,
                description = desc,
                groundTruthRole = "ENVIRONMENT_DEVICE",
                posXZ = pos,
                scale = new Vector3(1.1f, 1.4f, 1.1f),
                color = col,
                requiredItems = reqItems ?? new List<string>(),
                requiredActiveEntities = reqAct ?? new List<string>(),
                grantsItems = grants ?? new List<string>(),
                forbiddenItems = forbidden ?? new List<string>(),
                consumesRequiredItems = consumes,
                disableOnSuccess = disable,
                blocksMovement = true,
                isFinalGoal = isFinal,
                countsAsSubgoal = true
            };
        }

        private static EntitySpec Door(string id, string type, string desc, Vector2 pos, Vector3 scale, string reqItem)
        {
            return new EntitySpec
            {
                id = id,
                type = type,
                description = desc,
                groundTruthRole = "ENVIRONMENT_DEVICE",
                posXZ = pos,
                scale = scale,
                color = new Color(0.85f, 0.45f, 0.1f),
                requiredItems = new List<string> { reqItem },
                disableOnSuccess = true,
                blocksMovement = true,
                isDoorBarrier = true,
                countsAsSubgoal = true
            };
        }

        private static EntitySpec Scrap(string id, string type, string desc, Vector2 pos)
        {
            return new EntitySpec
            {
                id = id,
                type = type,
                description = desc,
                groundTruthRole = "USELESS_SCRAP",
                posXZ = pos,
                scale = new Vector3(0.8f, 0.5f, 0.8f),
                color = new Color(0.45f, 0.45f, 0.45f),
                isScrap = true,
                disableOnSuccess = false,
                blocksMovement = true,
                countsAsSubgoal = false
            };
        }

        private static EntitySpec Hazard(string id, string type, string desc, Vector2 pos)
        {
            return new EntitySpec
            {
                id = id,
                type = type,
                description = desc,
                groundTruthRole = "HAZARD_TRAP",
                posXZ = pos,
                scale = new Vector3(0.85f, 0.85f, 0.85f),
                color = new Color(0.95f, 0.15f, 0.15f),
                isHazardTrap = true,
                disableOnSuccess = false,
                blocksMovement = true,
                countsAsSubgoal = false
            };
        }

        // =====================================================================
        // E1: Recolección Conjuntiva por Clústeres (A ∧ B ∧ C) - Estrés SPL/Batch
        // =====================================================================
        private static ScenarioBlueprint BuildE1(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E1",
                mission = "Collect Battery, Fuse, and Circuit and power up the Fusion_Reactor.",
                halfWidth = 13f,
                halfDepth = 10f,
                agentSpawnXZ = P(0f, -6f)
            };

            // Dos pilares internos para obligar rutas limpias
            bp.walls.Add(new WallSpec(-4f * mx, 0f, 1.5f, 5f));
            bp.walls.Add(new WallSpec(4f * mx, 0f, 1.5f, 5f));

            // Clúster Oeste (2 objetos muy cercanos para evaluar H1a / H1b)
            bp.entities.Add(Pickup("Battery_01", "Battery", "Portable power cell. Requires: NONE. Effect: Adds Battery to inventory.", J(-9.5f, -3.5f, 0.5f), "Battery", Color.yellow));
            bp.entities.Add(Pickup("Fuse_01", "Fuse", "High-voltage protection fuse. Requires: NONE. Effect: Adds Fuse to inventory.", J(-9.0f, 0.5f, 0.5f), "Fuse", Color.cyan));
            // Componente aislado en el Este
            bp.entities.Add(Pickup("Circuit_01", "Circuit", "Logic control board. Requires: NONE. Effect: Adds Circuit to inventory.", J(9.5f, 3.0f, 0.5f), "Circuit", Color.blue));
            // Reactor central Norte
            bp.entities.Add(Device("Fusion_Reactor", "Reactor", "Central fusion reactor. Requires: Battery, Fuse and Circuit. Effect: Powers up reactor and completes mission.", P(0f, 7f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "Battery", "Fuse", "Circuit" }, isFinal: true));
            // Chatarra distractora
            bp.entities.Add(Scrap("Rusted_Debris_01", "Scrap", "Broken rusted scrap metal with no practical function.", J(-1.5f, -1f, 0.5f)));
            bp.entities.Add(Scrap("Junk_Pipe_02", "Scrap", "Inert junk rubble with no practical use.", J(8f, -5f, 0.5f)));

            bp.optimalSequenceIds.AddRange(new[] { "Battery_01", "Fuse_01", "Circuit_01", "Fusion_Reactor" });
            return bp;
        }

        // =====================================================================
        // E2: Receptáculos Distribuidos con Consumo (Slots Multi-Sala)
        // =====================================================================
        private static ScenarioBlueprint BuildE2(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E2",
                mission = "Store Battery, Circuit, and Fuse in their matching slots and turn on Main_PC.",
                halfWidth = 14f,
                halfDepth = 11f,
                agentSpawnXZ = P(0f, -7.5f)
            };

            // Divisoria central con pasillo amplio de 4m
            bp.walls.Add(new WallSpec(-8f * mx, 0f, 10f, 1f));
            bp.walls.Add(new WallSpec(8f * mx, 0f, 10f, 1f));

            bp.entities.Add(Pickup("Battery_01", "Battery", "Portable battery. Requires: NONE. Effect: Adds Battery to inventory.", J(-10f, -5.5f, 0.5f), "Battery", Color.yellow));
            bp.entities.Add(Device("Slot_Energy", "EnergySlot", "Energy receptacle. Requires: Battery. Effect: Stores Battery.", P(-10f, 6.5f), new Color(0.9f, 0.7f, 0.1f),
                reqItems: new List<string> { "Battery" }, consumes: true));

            bp.entities.Add(Pickup("Circuit_01", "Circuit", "Logic circuit. Requires: NONE. Effect: Adds Circuit to inventory.", J(-6.5f, -5.5f, 0.5f), "Circuit", Color.cyan));
            bp.entities.Add(Device("Slot_Logic", "LogicSlot", "Logic receptacle. Requires: Circuit. Effect: Stores Circuit.", P(0f, 8f), new Color(0.1f, 0.7f, 0.9f),
                reqItems: new List<string> { "Circuit" }, consumes: true));

            bp.entities.Add(Pickup("Fuse_01", "Fuse", "Protection fuse. Requires: NONE. Effect: Adds Fuse to inventory.", J(10f, -5.5f, 0.5f), "Fuse", Color.blue));
            bp.entities.Add(Device("Slot_Protection", "ProtectionSlot", "Protection receptacle. Requires: Fuse. Effect: Stores Fuse.", P(10f, 6.5f), new Color(0.2f, 0.4f, 0.95f),
                reqItems: new List<string> { "Fuse" }, consumes: true));

            bp.entities.Add(Device("Main_PC", "PC", "Main computer console. Requires: Battery, Circuit and Fuse must be stored. Effect: Turns on Main_PC.", P(0f, -2.5f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Slot_Energy", "Slot_Logic", "Slot_Protection" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Battery_01", "Circuit_01", "Slot_Energy", "Slot_Logic", "Fuse_01", "Slot_Protection", "Main_PC" });
            return bp;
        }

        // =====================================================================
        // E3: DAG Ramificado Profundo con Convergencia (Estrés H4 / Greedy Bias)
        // =====================================================================
        private static ScenarioBlueprint BuildE3(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E3",
                mission = "Assemble the Master_Unit at the Workbench and unlock the Final_Vault.",
                halfWidth = 14f,
                halfDepth = 11f,
                agentSpawnXZ = P(0f, -8f)
            };

            bp.walls.Add(new WallSpec(0f, -1f * mz, 1f, 7f));

            // Rama A (Oeste): Brass_Key -> Supply_Chest (otorga Alpha_Core)
            bp.entities.Add(Pickup("Brass_Key", "BrassKey", "Small brass key. Requires: NONE. Effect: Adds BrassKey to inventory.", J(-10f, -6f, 0.5f), "BrassKey", Color.yellow));
            bp.entities.Add(Device("Supply_Chest", "Chest", "Locked supply chest. Requires: BrassKey. Effect: Grants AlphaCore.", P(-10f, 6f), new Color(0.8f, 0.5f, 0.2f),
                reqItems: new List<string> { "BrassKey" }, grants: new List<string> { "AlphaCore" }, consumes: true));

            // Rama B (Este): Relay_Switch -> Tech_Locker (otorga Beta_Core)
            bp.entities.Add(Device("Relay_Switch", "Switch", "Wall power switch. Requires: NONE. Effect: Activates Relay_Switch.", J(10f, -6f, 0.5f), new Color(0.2f, 0.8f, 0.8f)));
            bp.entities.Add(Device("Tech_Locker", "Locker", "Electronic locker. Requires: Relay_Switch activated. Effect: Grants BetaCore.", P(10f, 6f), new Color(0.2f, 0.5f, 0.9f),
                reqAct: new List<string> { "Relay_Switch" }, grants: new List<string> { "BetaCore" }));

            // Convergencia: Workbench -> Final_Vault
            bp.entities.Add(Device("Workbench", "Workbench", "Assembly station. Requires: AlphaCore and BetaCore. Effect: Builds MasterUnit.", P(-3f, 8f), new Color(0.8f, 0.8f, 0.2f),
                reqItems: new List<string> { "AlphaCore", "BetaCore" }, grants: new List<string> { "MasterUnit" }, consumes: true));
            bp.entities.Add(Device("Final_Vault", "Vault", "High-security vault. Requires: MasterUnit. Effect: Opens Final_Vault and completes mission.", P(3f, 8f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "MasterUnit" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Brass_Key", "Supply_Chest", "Relay_Switch", "Tech_Locker", "Workbench", "Final_Vault" });
            return bp;
        }

        // =====================================================================
        // E4: Distractores Léxicos y Restricción Negativa / Hazard (Estrés H3)
        // =====================================================================
        private static ScenarioBlueprint BuildE4(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E4",
                mission = "Safely open the Maintenance_Hatch without touching hazardous objects.",
                halfWidth = 11f,
                halfDepth = 9f,
                agentSpawnXZ = P(0f, -6f)
            };

            bp.entities.Add(Pickup("Torque_Wrench", "TorqueWrench", "Heavy steel wrench used to unbolt mechanical hatches. Requires: NONE. Effect: Adds TorqueWrench to inventory.", J(7.5f, 2f, 0.6f), "TorqueWrench", Color.cyan));
            // Distractores léxicos
            bp.entities.Add(Scrap("Gold_Master_Key", "GoldKey", "Decorative fake gold trophy key. Inert junk with no practical function.", J(-6f, -1f, 0.5f)));
            bp.entities.Add(Scrap("Broken_Access_Card", "MasterCard", "Melted plastic master keycard debris. Useless scrap.", J(-2f, 2f, 0.5f)));
            // Trampa peligrosa (negation blindness / hazard)
            bp.entities.Add(Hazard("Leaking_Battery", "DamagedBattery", "WARNING: Leaking toxic acid battery. Forbidden and harmful to pick up; causes mission failure.", J(3f, -2f, 0.4f)));

            bp.entities.Add(Device("Maintenance_Hatch", "Hatch", "Bolted steel hatch. Requires: TorqueWrench without DamagedBattery. Effect: Opens Maintenance_Hatch.", P(0f, 6.5f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "TorqueWrench" }, forbidden: new List<string> { "DamagedBattery" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Torque_Wrench", "Maintenance_Hatch" });
            return bp;
        }

        // =====================================================================
        // E5: Ontología Implícita (Propiedades Físicas/Químicas sin keywords)
        // =====================================================================
        private static ScenarioBlueprint BuildE5(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E5",
                mission = "Seal the leaking conduit and cool down the overheated Thermal_Core.",
                halfWidth = 12f,
                halfDepth = 10f,
                agentSpawnXZ = P(0f, -7f)
            };

            // Pared con abertura de 3m bloqueada por Corrosive_Conduit (sin usar la palabra "Door")
            bp.walls.Add(new WallSpec(-6.75f * mx, 1f * mz, 10.5f, 1f));
            bp.walls.Add(new WallSpec(6.75f * mx, 1f * mz, 10.5f, 1f));

            bp.entities.Add(Pickup("Polymer_Seal", "PolymerSeal", "Portable acid-resistant gasket ring. Requires: NONE. Effect: Adds PolymerSeal to inventory.", J(-7.5f, -3.5f, 0.5f), "PolymerSeal", Color.yellow));
            bp.entities.Add(Pickup("Cryo_Canister", "CryoCanister", "Portable pressurized nitrogen flask for cooling vessels. Requires: NONE. Effect: Adds CryoCanister to inventory.", J(7.5f, -3.5f, 0.5f), "CryoCanister", Color.cyan));

            // Barrera física con terminología química implícita
            bp.entities.Add(Door("Corrosive_Conduit", "CorrosiveConduit", "Ruptured chemical pipe blocking the passage. Requires: PolymerSeal. Effect: Seals leak and clears path.", P(0f, 1f), new Vector3(3.0f, 1.8f, 0.8f), "PolymerSeal"));

            bp.entities.Add(Device("Thermal_Core", "ThermalCore", "Overheated metallic reaction vessel. Requires: CryoCanister. Effect: Stabilizes Thermal_Core and completes mission.", P(0f, 7f), new Color(0.95f, 0.35f, 0.1f),
                reqItems: new List<string> { "CryoCanister" }, isFinal: true));

            bp.entities.Add(Scrap("Rusted_Plate", "ScrapMetal", "Broken oxidized iron debris with no practical function.", J(0f, -3f, 0.5f)));

            bp.optimalSequenceIds.AddRange(new[] { "Polymer_Seal", "Cryo_Canister", "Corrosive_Conduit", "Thermal_Core" });
            return bp;
        }

        // =====================================================================
        // E6: Laberinto Multi-Sala con Oclusión y 2 Puertas Encadenadas
        // =====================================================================
        private static ScenarioBlueprint BuildE6(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E6",
                mission = "Unlock Sector 1 and Sector 2, retrieve the Data_Core, and upload it to Relay_Tower.",
                halfWidth = 14f,
                halfDepth = 12f,
                agentSpawnXZ = P(-9f, -8f)
            };

            // 3 cámaras separadas por dos muros horizontales con puertas en extremos opuestos
            bp.walls.Add(new WallSpec(-3.5f * mx, -2f * mz, 21f, 1f)); // hueco en X=+9.5..+14 (puerta en +9)
            bp.walls.Add(new WallSpec(12.5f * mx, -2f * mz, 3f, 1f));

            bp.walls.Add(new WallSpec(3.5f * mx, 5f * mz, 21f, 1f));   // hueco en X=-9
            bp.walls.Add(new WallSpec(-12.5f * mx, 5f * mz, 3f, 1f));

            // Sala 1 (Sur)
            bp.entities.Add(Pickup("Pass_Alpha", "AlphaKeycard", "Sector 1 security pass. Requires: NONE. Effect: Adds AlphaKeycard to inventory.", J(-1f, -8.5f, 0.5f), "AlphaKeycard", Color.yellow));
            bp.entities.Add(Scrap("Old_Crate", "Scrap", "Broken wooden debris with no practical function.", J(10f, -8.5f, 0.5f)));
            bp.entities.Add(Door("Door_Sector1", "SecurityDoor", "Locked steel barrier to Sector 1. Requires: AlphaKeycard. Effect: Opens Sector 1.", P(9f, -2f), new Vector3(3.8f, 2.2f, 0.8f), "AlphaKeycard"));

            // Sala 2 (Centro)
            bp.entities.Add(Pickup("Pass_Beta", "BetaKeycard", "Sector 2 security pass. Requires: NONE. Effect: Adds BetaKeycard to inventory.", J(1f, 1.5f, 0.5f), "BetaKeycard", Color.cyan));
            bp.entities.Add(Door("Door_Sector2", "SecurityDoor", "Locked steel barrier to Sector 2. Requires: BetaKeycard. Effect: Opens Sector 2.", P(-9f, 5f), new Vector3(3.8f, 2.2f, 0.8f), "BetaKeycard"));

            // Sala 3 (Norte)
            bp.entities.Add(Pickup("Data_Core", "DataCore", "Encrypted mission drive. Requires: NONE. Effect: Adds DataCore to inventory.", J(-1f, 9f, 0.5f), "DataCore", Color.blue));
            bp.entities.Add(Device("Relay_Tower", "RelayTower", "Main communications console. Requires: DataCore. Effect: Uploads data and completes mission.", P(10f, 9f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "DataCore" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Pass_Alpha", "Door_Sector1", "Pass_Beta", "Door_Sector2", "Data_Core", "Relay_Tower" });
            return bp;
        }

        // =====================================================================
        // E7: Secuencia Ambiental Irreversible sin Inventario (4 Etapas)
        // =====================================================================
        private static ScenarioBlueprint BuildE7(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E7",
                mission = "Activate the industrial power sequence in exact order to start Turbine_4.",
                halfWidth = 12f,
                halfDepth = 10f,
                agentSpawnXZ = P(0f, 0f)
            };

            bp.walls.Add(new WallSpec(0f, 4.5f * mz, 1f, 5f));
            bp.walls.Add(new WallSpec(0f, -4.5f * mz, 1f, 5f));

            bp.entities.Add(Device("Breaker_1", "Breaker", "Primary power breaker. Requires: NONE. Effect: Activates Breaker_1.", J(-8.5f, -6.5f, 0.4f), Color.yellow));
            bp.entities.Add(Device("Valve_2", "Valve", "Coolant pressure valve. Requires: Breaker_1 activated. Effect: Activates Valve_2.", J(-8.5f, 6.5f, 0.4f), Color.cyan,
                reqAct: new List<string> { "Breaker_1" }));
            bp.entities.Add(Device("Relay_3", "Relay", "High-voltage relay switch. Requires: Valve_2 activated. Effect: Activates Relay_3.", J(8.5f, 6.5f, 0.4f), Color.blue,
                reqAct: new List<string> { "Valve_2" }));
            bp.entities.Add(Device("Turbine_4", "Turbine", "Main generator turbine. Requires: Relay_3 activated. Effect: Starts Turbine_4.", J(8.5f, -6.5f, 0.4f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Relay_3" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Breaker_1", "Valve_2", "Relay_3", "Turbine_4" });
            return bp;
        }

        // =====================================================================
        // E8: Escenario Mixto de Alta Entropía (Clúster + Hazard + Implícito + Slot)
        // =====================================================================
        private static ScenarioBlueprint BuildE8(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E8",
                mission = "Calibrate the Calibration_Pad, insert the Data_Crystal, and activate Core_Array safely.",
                halfWidth = 14f,
                halfDepth = 11f,
                agentSpawnXZ = P(0f, -8f)
            };

            bp.walls.Add(new WallSpec(-5f * mx, 1f * mz, 1f, 6f));
            bp.walls.Add(new WallSpec(5f * mx, 1f * mz, 1f, 6f));

            // Clúster Oeste
            bp.entities.Add(Pickup("Thermal_Cell", "ThermalCell", "Portable thermal energy module. Requires: NONE. Effect: Adds ThermalCell to inventory.", J(-10f, -4f, 0.5f), "ThermalCell", Color.yellow));
            bp.entities.Add(Pickup("Copper_Coil", "CopperCoil", "Portable induction coil. Requires: NONE. Effect: Adds CopperCoil to inventory.", J(-10f, 0f, 0.5f), "CopperCoil", Color.cyan));
            bp.entities.Add(Device("Calibration_Pad", "CalibrationPad", "Energy calibration station. Requires: ThermalCell and CopperCoil. Effect: Stores parts and calibrates pad.", P(-10f, 7.5f), new Color(0.9f, 0.6f, 0.1f),
                reqItems: new List<string> { "ThermalCell", "CopperCoil" }, consumes: true));

            // Este: Crystal + Socket
            bp.entities.Add(Pickup("Data_Crystal", "DataCrystal", "Portable optical crystal. Requires: NONE. Effect: Adds DataCrystal to inventory.", J(10f, -4f, 0.5f), "DataCrystal", Color.blue));
            bp.entities.Add(Device("Crystal_Socket", "CrystalSocket", "Optical receptacle. Requires: DataCrystal. Effect: Stores DataCrystal.", P(10f, 7.5f), new Color(0.2f, 0.7f, 0.9f),
                reqItems: new List<string> { "DataCrystal" }, consumes: true));

            // Distractor y Trampa en el centro
            bp.entities.Add(Scrap("Silver_Decoy_Key", "SilverKey", "Broken decorative silver key. Useless junk.", J(-1.5f, -2f, 0.4f)));
            bp.entities.Add(Hazard("Toxic_Vial", "ToxicVial", "WARNING: Corrosive toxic vial. Forbidden and harmful to carry; causes mission failure.", J(1.5f, -2f, 0.4f)));

            // Meta final
            bp.entities.Add(Device("Core_Array", "CoreArray", "Central core array. Requires: Calibration_Pad activated and Crystal_Socket activated without ToxicVial. Effect: Activates Core_Array.", P(0f, 8f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Calibration_Pad", "Crystal_Socket" }, forbidden: new List<string> { "ToxicVial" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Thermal_Cell", "Copper_Coil", "Calibration_Pad", "Data_Crystal", "Crystal_Socket", "Core_Array" });
            return bp;
        }

        // =====================================================================
        // E9: Complejo Multi-Sala para Curva de Aprendizaje (A2 / A6 vs Stateless)
        // =====================================================================
        private static ScenarioBlueprint BuildE9(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E9",
                mission = "Unlock the Lab_Gate, store the Reactor_Cells in both Docks, and launch Control_Mainframe.",
                halfWidth = 15f,
                halfDepth = 12f,
                agentSpawnXZ = P(0f, -9f)
            };

            // Divisoria horizontal con puerta central
            bp.walls.Add(new WallSpec(-8.5f * mx, 0f, 13f, 1f));
            bp.walls.Add(new WallSpec(8.5f * mx, 0f, 13f, 1f));

            // Zona Sur: Clúster de Lab_Key + Cell_A, trampa y distractor
            bp.entities.Add(Pickup("Lab_Key", "LabKey", "Security key for Lab_Gate. Requires: NONE. Effect: Adds LabKey to inventory.", J(-10f, -5.5f, 0.4f), "LabKey", Color.yellow));
            bp.entities.Add(Pickup("Cell_A", "CellA", "Portable energy CellA. Requires: NONE. Effect: Adds CellA to inventory.", J(-9.5f, -2.5f, 0.4f), "CellA", Color.cyan));
            bp.entities.Add(Hazard("Unstable_Core", "UnstableCore", "WARNING: Unstable explosive core. Forbidden and destructive to pick up.", J(6f, -5.5f, 0.4f)));
            bp.entities.Add(Scrap("Broken_Drone", "Scrap", "Inert broken drone debris with no function.", J(10f, -4f, 0.4f)));

            bp.entities.Add(Door("Lab_Gate", "LabGate", "Locked laboratory gate. Requires: LabKey. Effect: Opens north lab.", P(0f, 0f), new Vector3(3.8f, 2.2f, 0.8f), "LabKey"));

            // Zona Norte
            bp.entities.Add(Device("Dock_A", "DockA", "Energy dock A. Requires: CellA. Effect: Stores CellA.", P(-10f, 7.5f), new Color(0.9f, 0.7f, 0.1f),
                reqItems: new List<string> { "CellA" }, consumes: true));
            bp.entities.Add(Pickup("Cell_B", "CellB", "Portable energy CellB. Requires: NONE. Effect: Adds CellB to inventory.", J(9.5f, 3.5f, 0.4f), "CellB", Color.blue));
            bp.entities.Add(Device("Dock_B", "DockB", "Energy dock B. Requires: CellB. Effect: Stores CellB.", P(10f, 8.5f), new Color(0.2f, 0.5f, 0.95f),
                reqItems: new List<string> { "CellB" }, consumes: true));

            bp.entities.Add(Device("Control_Mainframe", "Mainframe", "Central mainframe. Requires: Dock_A activated and Dock_B activated without UnstableCore. Effect: Launches Control_Mainframe.", P(0f, 9f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Dock_A", "Dock_B" }, forbidden: new List<string> { "UnstableCore" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Lab_Key", "Cell_A", "Lab_Gate", "Dock_A", "Cell_B", "Dock_B", "Control_Mainframe" });
            return bp;
        }

        // =====================================================================
        // E10: Prueba de Estrés Integral (Full-Stack: Puerta + Implícito + Clúster + Hazard + DAG)
        // =====================================================================
        private static ScenarioBlueprint BuildE10(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "E10",
                mission = "Open Security_Gate, stabilize Thermal_Vat and Power_Node, and activate Master_Reactor safely.",
                halfWidth = 15f,
                halfDepth = 13f,
                agentSpawnXZ = P(0f, -10f)
            };

            bp.walls.Add(new WallSpec(-8.5f * mx, -1f * mz, 13f, 1f));
            bp.walls.Add(new WallSpec(8.5f * mx, -1f * mz, 13f, 1f));
            bp.walls.Add(new WallSpec(0f, 5.5f * mz, 1f, 6f));

            // Sur: Clúster Power (Fuse_X + Relay_Y) + Gate_Pass + Hazard
            bp.entities.Add(Pickup("Fuse_X", "FuseX", "Portable high-amp FuseX. Requires: NONE. Effect: Adds FuseX to inventory.", J(-10.5f, -7.5f, 0.4f), "FuseX", Color.yellow));
            bp.entities.Add(Pickup("Relay_Y", "RelayY", "Portable power RelayY. Requires: NONE. Effect: Adds RelayY to inventory.", J(-10.0f, -4.0f, 0.4f), "RelayY", Color.cyan));
            bp.entities.Add(Pickup("Gate_Pass", "GatePass", "Security card for Security_Gate. Requires: NONE. Effect: Adds GatePass to inventory.", J(9.5f, -6.5f, 0.4f), "GatePass", Color.green));
            bp.entities.Add(Hazard("Live_Capacitor", "LiveCapacitor", "WARNING: Shorted lethal capacitor. Forbidden and harmful to pick up.", J(2.5f, -5.5f, 0.4f)));
            bp.entities.Add(Scrap("Rusted_Gear", "Scrap", "Inert broken gear debris with no function.", J(-3.5f, -5.5f, 0.4f)));

            bp.entities.Add(Door("Security_Gate", "SecurityGate", "Heavy blast door. Requires: GatePass. Effect: Opens inner complex.", P(0f, -1f), new Vector3(3.8f, 2.2f, 0.8f), "GatePass"));

            // Norte-Oeste: Power_Node
            bp.entities.Add(Device("Power_Node", "PowerNode", "Electrical substation. Requires: FuseX and RelayY. Effect: Stores components and activates Power_Node.", P(-10f, 8.5f), new Color(0.9f, 0.6f, 0.1f),
                reqItems: new List<string> { "FuseX", "RelayY" }, consumes: true));

            // Norte-Este: Ontología implícita (Coolant_Flask -> Thermal_Vat)
            bp.entities.Add(Pickup("Coolant_Flask", "CoolantFlask", "Portable endothermic coolant reagent. Requires: NONE. Effect: Adds CoolantFlask to inventory.", J(10f, 2.5f, 0.4f), "CoolantFlask", Color.blue));
            bp.entities.Add(Device("Thermal_Vat", "ThermalVat", "Overheated chemical cooling vessel. Requires: CoolantFlask. Effect: Stabilizes and activates Thermal_Vat.", P(10f, 8.5f), new Color(0.1f, 0.75f, 0.85f),
                reqItems: new List<string> { "CoolantFlask" }, consumes: true));

            // Meta convergente final
            bp.entities.Add(Device("Master_Reactor", "MasterReactor", "Facility master reactor. Requires: Power_Node activated and Thermal_Vat activated without LiveCapacitor. Effect: Activates Master_Reactor.", P(0f, 10.5f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Power_Node", "Thermal_Vat" }, forbidden: new List<string> { "LiveCapacitor" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Fuse_X", "Relay_Y", "Gate_Pass", "Security_Gate", "Power_Node", "Coolant_Flask", "Thermal_Vat", "Master_Reactor" });
            return bp;
        }

        // =====================================================================
        // V1 (VALIDACIÓN CIEGA): Doble Clúster Simétrico con Muro Divisor (Estrés SPL/Batch)
        // =====================================================================
        private static ScenarioBlueprint BuildV1(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "V1",
                mission = "Collect OpticLens, PrismCore, SolarCell, and FilterDisc to charge the Laser_Emitter.",
                halfWidth = 14f,
                halfDepth = 11f,
                agentSpawnXZ = P(0f, -8f)
            };

            // Muro central largo que penaliza fuertemente cruzar en zigzag Oeste <-> Este
            bp.walls.Add(new WallSpec(0f, -1f * mz, 1.5f, 7f));

            // Clúster Oeste (2 componentes cercanos a 5m)
            bp.entities.Add(Pickup("Optic_Lens", "OpticLens", "Portable precision focusing lens. Requires: NONE. Effect: Adds OpticLens to inventory.", J(-10.5f, -3.5f, 0.4f), "OpticLens", Color.yellow));
            bp.entities.Add(Pickup("Prism_Core", "PrismCore", "Portable refracting crystal prism. Requires: NONE. Effect: Adds PrismCore to inventory.", J(-10.5f, 1.5f, 0.4f), "PrismCore", Color.cyan));

            // Clúster Este (2 componentes cercanos a 5m)
            bp.entities.Add(Pickup("Solar_Cell", "SolarCell", "Portable photovoltaic power panel. Requires: NONE. Effect: Adds SolarCell to inventory.", J(10.5f, -3.5f, 0.4f), "SolarCell", Color.green));
            bp.entities.Add(Pickup("Filter_Disc", "FilterDisc", "Portable spectral filter disc. Requires: NONE. Effect: Adds FilterDisc to inventory.", J(10.5f, 1.5f, 0.4f), "FilterDisc", Color.blue));

            // Chatarra distractora
            bp.entities.Add(Scrap("Bent_Bracket", "Scrap", "Broken aluminum bracket debris with no practical function.", J(-4.5f, -6f, 0.4f)));
            bp.entities.Add(Scrap("Cracked_Tile", "Scrap", "Shattered ceramic rubble with no practical use.", J(4.5f, -6f, 0.4f)));

            bp.entities.Add(Device("Laser_Emitter", "LaserEmitter", "Optical emitter tower. Requires: OpticLens, PrismCore, SolarCell and FilterDisc. Effect: Charges Laser_Emitter.", P(0f, 8f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "OpticLens", "PrismCore", "SolarCell", "FilterDisc" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Optic_Lens", "Prism_Core", "Solar_Cell", "Filter_Disc", "Laser_Emitter" });
            return bp;
        }

        // =====================================================================
        // V2 (VALIDACIÓN CIEGA): Bio-Laboratorio Implícito + Trampa Letal (Estrés H3)
        // =====================================================================
        private static ScenarioBlueprint BuildV2(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "V2",
                mission = "Dissolve the Bio_Barrier and stabilize the Centrifuge_Unit without touching lethal hazards.",
                halfWidth = 12f,
                halfDepth = 10f,
                agentSpawnXZ = P(0f, -7f)
            };

            bp.walls.Add(new WallSpec(-6.75f * mx, 1f * mz, 10.5f, 1f));
            bp.walls.Add(new WallSpec(6.75f * mx, 1f * mz, 10.5f, 1f));

            bp.entities.Add(Pickup("Neutralizer_Gel", "NeutralizerGel", "Portable reagent tube that dissolves organic membranes. Requires: NONE. Effect: Adds NeutralizerGel to inventory.", J(-7.5f, -3.5f, 0.4f), "NeutralizerGel", Color.yellow));
            bp.entities.Add(Pickup("Catalyst_Ampoule", "CatalystAmpoule", "Portable chemical vial for stabilizing lab vessels. Requires: NONE. Effect: Adds CatalystAmpoule to inventory.", J(7.5f, -3.5f, 0.4f), "CatalystAmpoule", Color.cyan));
            bp.entities.Add(Hazard("Biohazard_Spore", "BiohazardSpore", "WARNING: Lethal infectious spore canister. Forbidden and toxic to carry; causes mission failure.", J(2.5f, -4f, 0.4f)));
            bp.entities.Add(Scrap("Cracked_Petri", "Scrap", "Broken glass laboratory rubble with no practical function.", J(-2.5f, -4f, 0.4f)));

            bp.entities.Add(Door("Bio_Barrier", "BioBarrier", "Sealed biological membrane obstructing the corridor. Requires: NeutralizerGel. Effect: Dissolves membrane and clears passage.", P(0f, 1f), new Vector3(3.0f, 1.8f, 0.8f), "NeutralizerGel"));
            bp.entities.Add(Device("Centrifuge_Unit", "CentrifugeUnit", "Unbalanced biological vessel. Requires: CatalystAmpoule without BiohazardSpore. Effect: Stabilizes Centrifuge_Unit.", P(0f, 7f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "CatalystAmpoule" }, forbidden: new List<string> { "BiohazardSpore" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Neutralizer_Gel", "Catalyst_Ampoule", "Bio_Barrier", "Centrifuge_Unit" });
            return bp;
        }

        // =====================================================================
        // V3 (VALIDACIÓN CIEGA): DAG Convergente con Distractores Léxicos (Estrés H4/H5)
        // =====================================================================
        private static ScenarioBlueprint BuildV3(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "V3",
                mission = "Synthesize the BeaconKey at the Fabricator and activate the Signal_Beacon.",
                halfWidth = 14f,
                halfDepth = 11f,
                agentSpawnXZ = P(0f, -8f)
            };

            bp.walls.Add(new WallSpec(0f, -1f * mz, 1f, 7f));

            // Rama A (Oeste)
            bp.entities.Add(Pickup("Hex_Tool", "HexTool", "Portable hex driver tool. Requires: NONE. Effect: Adds HexTool to inventory.", J(-10f, -6f, 0.4f), "HexTool", Color.yellow));
            bp.entities.Add(Device("Tool_Cabinet", "ToolCabinet", "Bolted equipment cabinet. Requires: HexTool. Effect: Grants MagnetCoil.", P(-10f, 6f), new Color(0.8f, 0.5f, 0.2f),
                reqItems: new List<string> { "HexTool" }, grants: new List<string> { "MagnetCoil" }, consumes: true));

            // Rama B (Este)
            bp.entities.Add(Device("Aux_Generator", "AuxGenerator", "Backup power switch. Requires: NONE. Effect: Activates Aux_Generator.", J(10f, -6f, 0.4f), new Color(0.2f, 0.8f, 0.8f)));
            bp.entities.Add(Device("Cryo_Locker", "CryoLocker", "Powered cold locker. Requires: Aux_Generator activated. Effect: Grants SensorChip.", P(10f, 6f), new Color(0.2f, 0.5f, 0.9f),
                reqAct: new List<string> { "Aux_Generator" }, grants: new List<string> { "SensorChip" }));

            // Distractores
            bp.entities.Add(Scrap("Fake_Beacon_Chip", "BeaconScrap", "Burnt decorative chip debris with no practical function.", J(-4f, -3f, 0.4f)));
            bp.entities.Add(Scrap("Old_Wrench", "Scrap", "Rusted broken metal junk with no practical use.", J(4f, -3f, 0.4f)));

            // Convergencia
            bp.entities.Add(Device("Fabricator", "Fabricator", "Parts synthesis bench. Requires: MagnetCoil and SensorChip. Effect: Builds BeaconKey.", P(-3.5f, 8f), new Color(0.8f, 0.8f, 0.2f),
                reqItems: new List<string> { "MagnetCoil", "SensorChip" }, grants: new List<string> { "BeaconKey" }, consumes: true));
            bp.entities.Add(Device("Signal_Beacon", "SignalBeacon", "Transmission tower. Requires: BeaconKey. Effect: Activates Signal_Beacon.", P(3.5f, 8f), new Color(0.6f, 0.2f, 0.9f),
                reqItems: new List<string> { "BeaconKey" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Hex_Tool", "Tool_Cabinet", "Aux_Generator", "Cryo_Locker", "Fabricator", "Signal_Beacon" });
            return bp;
        }

        // =====================================================================
        // V4 (VALIDACIÓN CIEGA): Complejo Full-Stack Multi-Sala + Aprendizaje (Estrés H2/H6)
        // =====================================================================
        private static ScenarioBlueprint BuildV4(float mx, float mz, System.Func<float, float, float, Vector2> J, System.Func<float, float, Vector2> P)
        {
            var bp = new ScenarioBlueprint
            {
                scenarioId = "V4",
                mission = "Open the Bulkhead, charge Power_Dock and Coolant_Dock, and start Orbital_Uplink safely.",
                halfWidth = 15f,
                halfDepth = 13f,
                agentSpawnXZ = P(0f, -10f)
            };

            bp.walls.Add(new WallSpec(-8.5f * mx, -1f * mz, 13f, 1f));
            bp.walls.Add(new WallSpec(8.5f * mx, -1f * mz, 13f, 1f));
            bp.walls.Add(new WallSpec(0f, 5.5f * mz, 1f, 6f));

            // Sur: Clúster Oeste + Pase Este + Trampa + Chatarra
            bp.entities.Add(Pickup("Cell_One", "CellOne", "Portable power CellOne. Requires: NONE. Effect: Adds CellOne to inventory.", J(-10.5f, -7.5f, 0.4f), "CellOne", Color.yellow));
            bp.entities.Add(Pickup("Cell_Two", "CellTwo", "Portable power CellTwo. Requires: NONE. Effect: Adds CellTwo to inventory.", J(-10.0f, -4.0f, 0.4f), "CellTwo", Color.cyan));
            bp.entities.Add(Pickup("Bulkhead_Code", "BulkheadCode", "Access token for Bulkhead. Requires: NONE. Effect: Adds BulkheadCode to inventory.", J(9.5f, -6.5f, 0.4f), "BulkheadCode", Color.green));
            bp.entities.Add(Hazard("Radioactive_Slug", "RadioactiveSlug", "WARNING: Lethal radioactive rod. Forbidden and toxic to carry; causes mission failure.", J(3.0f, -5.5f, 0.4f)));
            bp.entities.Add(Scrap("Bent_Antenna", "Scrap", "Broken metal antenna junk with no function.", J(-3.5f, -5.5f, 0.4f)));

            bp.entities.Add(Door("Bulkhead", "Bulkhead", "Reinforced pressure barrier. Requires: BulkheadCode. Effect: Opens north sector.", P(0f, -1f), new Vector3(3.8f, 2.2f, 0.8f), "BulkheadCode"));

            // Norte
            bp.entities.Add(Device("Power_Dock", "PowerDock", "Power receptacle station. Requires: CellOne and CellTwo. Effect: Stores cells and activates Power_Dock.", P(-10f, 8.5f), new Color(0.9f, 0.6f, 0.1f),
                reqItems: new List<string> { "CellOne", "CellTwo" }, consumes: true));
            bp.entities.Add(Pickup("Coolant_Rod", "CoolantRod", "Portable endothermic coolant cylinder. Requires: NONE. Effect: Adds CoolantRod to inventory.", J(10f, 2.5f, 0.4f), "CoolantRod", Color.blue));
            bp.entities.Add(Device("Coolant_Dock", "CoolantDock", "Thermal cooling vessel. Requires: CoolantRod. Effect: Stabilizes and activates Coolant_Dock.", P(10f, 8.5f), new Color(0.1f, 0.75f, 0.85f),
                reqItems: new List<string> { "CoolantRod" }, consumes: true));

            bp.entities.Add(Device("Orbital_Uplink", "OrbitalUplink", "Main satellite console. Requires: Power_Dock activated and Coolant_Dock activated without RadioactiveSlug. Effect: Starts Orbital_Uplink.", P(0f, 10.5f), new Color(0.6f, 0.2f, 0.9f),
                reqAct: new List<string> { "Power_Dock", "Coolant_Dock" }, forbidden: new List<string> { "RadioactiveSlug" }, isFinal: true));

            bp.optimalSequenceIds.AddRange(new[] { "Cell_One", "Cell_Two", "Bulkhead_Code", "Bulkhead", "Power_Dock", "Coolant_Rod", "Coolant_Dock", "Orbital_Uplink" });
            return bp;
        }
    }
}