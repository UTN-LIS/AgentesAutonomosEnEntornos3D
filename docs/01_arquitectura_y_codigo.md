# Arquitectura del Sistema y Estructura del Código

Este documento explica cómo se comunican Unity, el servidor cognitivo en Python y el motor de decisión local (`kev-0.8b`), qué responsabilidad cumple cada archivo y qué parte del comportamiento corresponde a código determinista frente a decisiones del modelo.

---

## 1. Visión General (Arquitectura Desacoplada)

El sistema separa completamente el **cuerpo físico** (percepción visual, física y navegación en Unity) del **núcleo cognitivo** (razonamiento semántico y planificación estratégica en Python + `kev-0.8b`):

```text
┌──────────────────────────────┐        HTTP JSON         ┌──────────────────────────────┐     POST /v1/systemone     ┌────────────────────┐
│  Unity 6000.4.3f1 (C#)       │ ───────────────────────► │  Servidor Cognitivo (Python) │ ─────────────────────────► │  kev-0.8b (CPU)    │
│  Namespace: EmbodiedSLM      │   /start_run             │  FastAPI (puerto 8000)       │   Consultas estructuradas  │  Puerto 8009       │
│  • Visión FOV (110°, 24 m)   │   /start_episode         │  • Q1 (Ontología/Seguridad)  │   (type: "choice")         │  • Prefill-only    │
│  • Navegación A* en XZ       │   /plan_goal             │  • Q-Precondición atómica    │ ◄───────────────────────── │  • Pointer Head    │
│  • Interacciones y físicas   │   /end_episode           │  • Q2 (Selección de meta)    │   Opción + confidence      │  • Sin texto libre │
│  • Odometría y Gizmos        │ ◄─────────────────────── │  • Memoria episódica / Logs  │                            │                    │
└──────────────────────────────┘   Directiva + target_id  └──────────────────────────────┘                            └────────────────────┘
```

El bucle es **orientado a eventos** (*Event-Driven ReAct*): Unity **no** consulta al servidor en cada fotograma ni en cada paso de movimiento. Solo envía una petición `POST /plan_goal` cuando ocurre un evento discreto:

* `MISSION_START`: inicio del episodio tras el barrido panorámico inicial de 360°.
* `NEW_ENTITY_SPOTTED`: entra una entidad nueva no vista antes en el cono de visión.
* `INTERACTION_SUCCESS` / `INTERACTION_FAILED`: finaliza una interacción con un objeto o dispositivo.
* `TARGET_UNREACHABLE`: no existe camino transitable en el plano $XZ$ hacia el objetivo asignado.
* `FRONTIER_REACHED` / `FRONTIER_EXHAUSTED`: el agente llegó a una frontera de exploración o inspeccionó toda el área alcanzable.

---

## 2. Mapa de Archivos del Repositorio

### 2.1. Proyecto Unity (`AgentesAutonomosEnEntornos3DUnity/Assets/Scripts/EmbodiedSLM/`)

| Archivo | Clase(s) Principal(es) | Responsabilidad |
| :--- | :--- | :--- |
| `CognitiveAgentXZ.cs` | `CognitiveAgentXZ`, `EpisodeExecutionResult` | Cuerpo físico del agente: barrido visual FOV, seguimiento de trayectorias, ejecución de interacciones, encadenamiento de lotes (`INTERACT_BATCH`), odometría, límites de tiempo/eventos y visualización de *Gizmos*. |
| `XZSurfaceNavigator.cs` | `XZSurfaceNavigator` | Motor propio de navegación 2D sobre el plano $XZ$ sin `NavMesh`: grilla de ocupación (`nodeSpacing = 1.0 m`), búsqueda **A\*** de 8 direcciones sin recorte de esquinas, suavizado *String Pulling* (`SphereCastAll`) y búsqueda en anchura (BFS) hacia fronteras no inspeccionadas. |
| `InteractableEntity.cs` | `InteractableEntity`, `EntityRole` | Entidad polimórfica de escena (ítems recolectables, puertas, receptáculos con consumo, interruptores, trampas y objetivos finales). Gestiona requisitos, inventario, etiquetas flotantes 3D y reinicio de estado (`ResetState`). |
| `ObstacleWall.cs` | `ObstacleWall` | Componente marcador para muros y obstáculos sólidos que bloquean tanto A\* como la línea de visión. |
| `CognitiveApiClient.cs` | `CognitiveApiClient` y DTOs | Cliente HTTP (`UnityWebRequest`, timeout 120 s) y estructuras serializables exactas para comunicarse con FastAPI. |
| `CustomSceneRunner.cs` | `CustomSceneRunner`, `AgentOption` | Orquestador para **escenas personalizadas armadas a mano con Prefabs**. Detecta automáticamente entidades y límites de muros, reinicia la escena entre episodios consecutivos y calcula $L^*$ si se provee la secuencia óptima. |
| `ProceduralExperimentRunner.cs` | `ProceduralExperimentRunner` | Orquestador de la matriz experimental completa (`DevCalibration_Seed0`, `ValidationBlind_Full` o `Custom`) con soporte para reanudar corridas interrumpidas (`resumeExistingRun`). |
| `ScenarioCatalog.cs` | `ScenarioCatalog`, `ScenarioBlueprint` | Generador determinista por semilla de los 14 escenarios de evaluación (`E1`–`E10` base y `V1`–`V4` de validación ciega). |

### 2.2. Servidor Cognitivo (`server/`)

| Archivo | Responsabilidad |
| :--- | :--- |
| `main.py` | Aplicación FastAPI que expone `/agents`, `/start_run`, `/start_episode`, `/plan_goal`, `/end_episode` y `/reset_memory/{agent_id}`. |
| `config.py` | URLs, puertos, timeouts y parámetros espaciales (`SPATIAL_CLUSTER_RADIUS_M = 7.5`, `MAX_BATCH_CANDIDATES = 3`). |
| `schemas.py` | Contratos Pydantic de entrada y salida sincronizados con `CognitiveApiClient.cs`. |
| `inference.py` | Cliente HTTP hacia `kev-0.8b` (`/v1/systemone`) con conteo de tokens y medición de latencia. |
| `agents/base_agent.py` | Implementación de la línea base **`A0`** (`BaseCognitiveAgent`) con *hooks* sobrescribibles para percepción (`Q1`), precondiciones (`Q-Precond`), selección estratégica (`Q2`) y fin de episodio. |
| `agents/variants.py` | Subclases que implementan las variantes experimentales **`A1a`**, **`A1b`**, **`A2`**, **`A3`**, **`A4`**, **`A5`**, **`A6`**, **`A7`** y **`A7_Lite`**. |
| `agents/__init__.py` | Registro central (`build_agent_registry`) que instancia y expone todos los agentes disponibles. |
| `memory_store.py` | Almacén persistente de memoria episódica con auditoría post-episodio, pesos, escalado y *rollback* automático (usado por `A2`, `A6`, `A7` y `A7_Lite`). |
| `metrics_logger.py` | Gestor de corridas inmutables (`RunManager`): guarda `benchmark_summary.csv`, `episodes_log.jsonl`, trazas paso a paso en `traces/` y memoria en `memory/`. |
| `audit_runs.py` | Script de auditoría por consola para resumir métricas y diagnosticar fallos de una corrida guardada. |

---

## 3. Pipeline Cognitivo (`POST /plan_goal`)

Cada vez que Unity dispara un evento cognitivo, `BaseCognitiveAgent.plan_goal()` ejecuta cuatro pasos secuenciales:

1. **Percepción Semántica (`Q1` — `classify_spotted_entities`):**
   * Solo evalúa las entidades que aparecen en `newly_spotted` y cuyo tipo (o tipo + descripción) no esté en caché.
   * `kev-0.8b` clasifica cada objeto en:
     * `PICKUP_ITEM`: objeto portátil recolectable.
     * `ENVIRONMENT_DEVICE`: dispositivo, puerta, receptáculo o consola fija.
     * `USELESS_SCRAP`: chatarra inerte sin función (se descarta de la planificación).
     * `HAZARD_TRAP`: trampa peligrosa (en `A3`, `A6`, `A7`, `A7_Lite` y dinámicamente en `A2` tras aprender).
2. **Actualización de Memoria de Trabajo (`evaluate_react_feedback`):**
   * Compara el inventario actual contra el del evento previo. Si un ítem desapareció tras interactuar con éxito con un dispositivo, registra `"<Item> stored in <DeviceId>"` en `completed_states_memory`.
   * Si una interacción falló, marca ese dispositivo como bloqueado temporalmente (`entity_feedback_memory`) hasta que cambie el inventario o se complete otra acción.
3. **Verificación Atómica de Precondiciones (`Q-Precond` — `get_actionable_entities`):**
   * Los `PICKUP_ITEM` y dispositivos sin requisitos pasan directo a `actionable`.
   * Para dispositivos con requisitos, el servidor extrae cláusulas individuales ($A \land B \land C$), separa los dispositivos en dos bloques (`stored` para requisitos almacenados/activados vs. `combined` para inventario + estados), consulta caché y envía las cláusulas pendientes en un lote a `kev-0.8b`.
   * Cada cláusula positiva devuelve `READY` o `NOT_READY`; cada exclusión negativa (`without`, `forbidden` en `A3`/`A6`/`A7`/`A7_Lite`) se formula en afirmativo (`PRESENT`/`ABSENT`, donde `ABSENT` = satisfecha). Solo si el 100% de las cláusulas se cumple, el dispositivo pasa a `actionable`.
4. **Selección Estratégica (`Q2` — `select_strategic_goal`):**
   * `0` entidades accionables $\rightarrow$ devuelve `EXPLORE` ($0$ tokens).
   * `1` entidad accionable $\rightarrow$ la elige automáticamente ($0$ tokens).
   * `2+` entidades accionables $\rightarrow$ consulta a `kev-0.8b` inyectando la misión, el inventario, las metas listas y un **Puente Semántico** con los dispositivos bloqueados. En `A1b`, `A6`, `A7` y `A7_Lite`, también ofrece hasta 3 lotes (`INTERACT_BATCH`) de dos `PICKUP_ITEM` separados por $\le 7.5\text{ m}$.

---

## 4. Frontera entre Código Determinista y Decisiones del Modelo

| Etapa | Código Determinista (Unity / Python) | Modelo `kev-0.8b` |
| :--- | :--- | :--- |
| **Percepción visual y eventos** | Cono FOV ($110^\circ$, $24\text{ m}$), oclusión por rayos, detección de eventos y límites ($240\text{ s}$ / $45$ eventos). | No interviene. |
| **Clasificación (`Q1`)** | Caché por tipo/descripción; guarda que impide clasificar un dispositivo fijo como trampa; *fallback* solo si falla la conexión. | Clasifica el rol funcional (`PICKUP_ITEM`, `ENVIRONMENT_DEVICE`, `USELESS_SCRAP`) y seguridad (`SAFE` / `HAZARD_TRAP`). |
| **Memoria de trabajo (ReAct)** | Seguimiento de inventario, registro de estados almacenados/activados y bloqueos temporales por fallo o inalcanzabilidad. | No interviene. |
| **Precondiciones (`Q-Precond`)** | División por expresiones regulares en cláusulas, separación de bloques (`stored`/`combined`), caché y conjunción estricta (AND). | Evalúa semánticamente cada cláusula frente al estado (`READY`/`NOT_READY` o `PRESENT`/`ABSENT`). |
| **Planificación (`Q2`)** | Casos triviales (0 metas $\rightarrow$ explorar; 1 meta $\rightarrow$ elegir); propuesta de hasta 3 lotes cercanos ($\le 7.5\text{ m}$) ordenados por distancia A\*. | Elige la mejor meta o lote entre 2 o más candidatos (y la fase causal en `A4`/`A6`). |
| **Navegación y ejecución** | A\* de 8 direcciones en $XZ$ (paso ortogonal $1.0\text{ m}$, diagonal $\sqrt{2}\text{ m}$, heurística euclidiana en $XZ$), *String Pulling* y BFS de fronteras. | No interviene. |
| **Aprendizaje (`A2`, `A6`, `A7`, `A7_Lite`)** | Auditoría post-episodio por umbrales fijos, activación de un catálogo cerrado de 6 plantillas textuales, pesos y *rollback* ante regresiones (sin LLM generativo). | Interpreta la regla activa inyectada o el cabezal de seguridad habilitado al asignar probabilidades en `Q1` y `Q2`. |

---

## 5. Motivos de Finalización de un Episodio

* **`COMPLETED`**: El agente cumplió todas las dependencias e interactuó con la entidad marcada como `isFinalGoal`.
* **`HAZARD_FAIL`**: El agente interactuó con una entidad marcada como `isHazardTrap`.
* **`STALLED`**: No quedan metas accionables ni fronteras explorables alcanzables (o falló la comunicación con el servidor).
* **`TIMEOUT`**: Se superó `episodeTimeoutS` (por defecto `240 s` en el runner procedural).
* **`LOOP`**: Se superó `maxCognitiveEvents` (por defecto `45` llamadas a `/plan_goal`).