# Guía de Extensión: Nuevos Agentes y Escenarios Procedurales

Esta guía está pensada para investigadores que deseen continuar el trabajo probando nuevas hipótesis cognitivas en Python o ampliando el catálogo procedural de Unity.

---

## 1. Crear una Nueva Variante de Agente en Python

Todas las variantes heredan de `BaseCognitiveAgent` (`server/agents/base_agent.py`), lo que evita duplicar la gestión de sesiones, telemetría, cálculo de SPL, trazas JSON y el bucle `plan_goal`.

### 1.1. Hooks Sobrescribibles en `BaseCognitiveAgent`

| Método | Etapa | Qué Permite Modificar |
| :--- | :--- | :--- |
| `_q1_cache_key(spotted)` | `Q1` | Clave de caché perceptual (por defecto `spotted.type`; `A2`/`A3` usan `type + description`). |
| `classify_single_entity(spotted, state)` | `Q1` | Prompt, criterios y cantidad de cabezales (ej. `role` + `safety` o 4 clases en 1 cabezal). |
| `_device_needs_verification(description)` | `Q-Precond` | Detección de si un dispositivo requiere verificación previa. |
| `extract_atomic_requirements(description)` | `Q-Precond` | Extracción de cláusulas positivas y/o negativas `(clause, is_negative)`. |
| `_format_precond_state(pool_name, pool_str, held_str)` | `Q-Precond` | Diccionario `state` enviado a `kev-0.8b` para verificar precondiciones. |
| `build_precond_question(...)` | `Q-Precond` | Pregunta y criterios (`READY`/`NOT_READY` o `PRESENT`/`ABSENT`) por cláusula. |
| `select_strategic_goal(state, actionable, locked)` | `Q2` | Contexto, orden espacial, lotes multi-meta (`INTERACT_BATCH`) o cabezales adicionales. |
| `on_episode_end(summary, req)` | Post-episodio | Consolidación de memoria entre episodios, auditoría o aprendizaje. |
| `reset_long_term_memory()` / `set_memory_dir(path)` | Ciclo de vida | Limpieza y persistencia de memoria a largo plazo por corrida. |

### 1.2. Ejemplo Mínimo: Crear el Agente `A8`

1. **Define la subclase** al final de `server/agents/variants.py`:

```python
class MiNuevoAgente(BaseCognitiveAgent):
    agent_id = "A8"
    description = "Mi nueva hipótesis cognitiva sobre BaseCognitiveAgent"

    def _format_precond_state(self, pool_name: str, pool_str: str, held_str: str) -> dict:
        # Ejemplo: incluir siempre held_inventory incluso en el bucket 'stored'
        # para resolver dispositivos mixtos (activated + without) como en V4.
        if pool_name == "stored":
            return {
                "stored_and_activated_states": pool_str,
                "held_inventory": held_str,
            }
        return {"current_progress": pool_str, "held_inventory": held_str}
```

2. **Regístralo** en `server/agents/__init__.py` dentro de `build_agent_registry(llm)`:

```python
from agents.variants import MiNuevoAgente
# ... dentro de build_agent_registry:
MiNuevoAgente(llm),
```

3. **Pruébalo desde Unity sin recompilar C#:**
   * Reinicia `python main.py` y verifica que `A8` aparezca en `GET http://127.0.0.1:8000/agents`.
   * En **`CustomSceneRunner`**: selecciona `Agent Type = Custom` y escribe `A8` en `Custom Agent Id`.
   * En **`ProceduralExperimentRunner`**: selecciona `Preset = Custom` y agrega `"A8"` en `Agents To Test`.

---

## 2. Agregar un Nuevo Escenario Procedural en Unity

Para añadir un escenario reproducible por semilla a la batería automática (`E1`–`E10`, `V1`–`V4`):

1. Abre `AgentesAutonomosEnEntornos3DUnity/Assets/Scripts/EmbodiedSLM/ScenarioCatalog.cs`.
2. Agrega el nuevo ID (por ejemplo, `"V5"`) al arreglo `ValidationScenarioIds` (o `AllScenarioIds`).
3. Añade el `case "V5": return BuildV5(mx, mz, J, P);` dentro de `ScenarioCatalog.Build(...)`.
4. Implementa `BuildV5(...)` usando los *helpers* ya disponibles:
   * `WallSpec(cx, cz, sx, sz)` para muros interiores (los 4 perimetrales se crean solos a partir de `halfWidth` y `halfDepth`).
   * `Pickup(...)`, `Device(...)`, `Door(...)`, `Scrap(...)` y `Hazard(...)` para entidades.
   * `J(x, z, jitter)` para posiciones con reflexión y leve perturbación por semilla; `P(x, z)` para posiciones reflejadas exactas.
   * Completa `bp.optimalSequenceIds` con los IDs en orden óptimo para el cálculo automático de $L^*$ y `SPL`.
5. Si el escenario requiere múltiples episodios consecutivos por semilla para evaluar aprendizaje (como `E9` y `V4`), agrégalo en la condición `isLearningScenario` y en `CalculateTotalRuns()` dentro de `ProceduralExperimentRunner.cs`.

---

## 3. Conectar Otros Modelos System 1

El servidor está desacoplado del motor de inferencia mediante `server/inference.py` (`KevClient`). Para evaluar otro modelo compatible con el contrato `POST /v1/systemone` (como nuevas versiones de `Laya` u otros motores de decisión locales):

```powershell
$env:KEV_URL = "[http://127.0.0.1:8010/v1/systemone](http://127.0.0.1:8010/v1/systemone)"
$env:KEV_MODEL = "nombre-del-modelo"
$env:KEV_TIMEOUT_SECONDS = "60.0"
python main.py
```

Si deseas integrar un backend con otro formato de API, solo necesitas implementar el método `predict(state: dict, questions: dict) -> Tuple[dict, int, float]` en `server/inference.py` devolviendo `(respuestas_por_clave, tokens_estimados, latencia_s)`.