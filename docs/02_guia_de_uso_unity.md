# Guía Paso a Paso: Instalación y Ejecución en Unity

Esta guía cubre todo lo necesario para poner en marcha el servidor de `kev-0.8b`, la API cognitiva en Python y ejecutar tanto escenas personalizadas como la batería procedural en Unity.

---

## 1. Requisitos Previos

* **Python:** `3.11.9`
* **Unity:** `6000.4.3f1` (instalado mediante Unity Hub)
* **Motor local `kev-0.8b`:** Repositorio [`jaredpalmer/kev`](https://github.com/jaredpalmer/kev) instalado y operativo en CPU.
* **Hardware de referencia:** Funciona 100% en CPU (probado en Intel Core i5-11400, 16 GB RAM, sin GPU dedicada).

---

## 2. Paso 1 — Iniciar el Motor `kev-0.8b`

Inicia el servidor local de `kev-0.8b` asegurándote de que quede escuchando en el endpoint por defecto:

```text
[http://127.0.0.1:8009/v1/systemone](http://127.0.0.1:8009/v1/systemone)
```

*(Si ejecutas `kev-0.8b` en otro host o puerto, define la variable de entorno `KEV_URL` antes de lanzar el servidor Python.)*

---

## 3. Paso 2 — Configurar y Lanzar el Servidor Python (`server/`)

Abre una terminal en la carpeta `server/` del repositorio:

```powershell
cd server
python -m venv venv

# En Windows (PowerShell):
.\venv\Scripts\Activate.ps1

# En Linux / macOS:
# source venv/bin/activate

pip install -r requirements.txt
python main.py
```

### Verificación de arranque
En consola deberías ver el listado de agentes registrados (`A0, A1a, A1b, A2, A3, A4, A5, A6, A7, A7_Lite`) y el servidor escuchando en `http://127.0.0.1:8000`. También puedes comprobarlo abriendo en el navegador:

```text
[http://127.0.0.1:8000/agents](http://127.0.0.1:8000/agents)
```

*(Opcional: si deseas ejecutar scripts de análisis o generación de gráficos, instala además `pip install -r requirements-analysis.txt`.)*

---

## 4. Paso 3 — Abrir el Proyecto en Unity

1. Abre **Unity Hub** y haz clic en **Add → Add project from disk**.
2. Selecciona la carpeta **`AgentesAutonomosEnEntornos3DUnity/`** dentro del repositorio.
3. Verifica que la versión seleccionada sea **`6000.4.3f1`** y abre el proyecto.
4. Espera a que Unity compile los scripts de `Assets/Scripts/EmbodiedSLM/` (la consola debe quedar sin errores rojos).

---

## 5. Paso 4 — Ejecutar una Escena

El proyecto incluye dos escenas listas para usar dentro de `Assets/Scenes/`:

### Opción A: Escena de demostración armada con Prefabs (`Sandbox_PrefabDemo.unity`)
Ideal para ver al agente funcionar en tiempo real, cambiar de variante cognitiva y probar cómo interactúa con objetos colocados a mano:

1. Abre `Assets/Scenes/Sandbox_PrefabDemo.unity`.
2. En la jerarquía (*Hierarchy*), selecciona el GameObject **`CustomSceneRunner`**.
3. En el *Inspector*, ajusta:
   * **`Agent Type`**: elige cualquiera de los 10 agentes en el desplegable (`A0` a `A7_Lite`).
     * Recomendado para uso general / mapas nuevos: **`A2`** (si pruebas `Consecutive Episodes = 2`, verás cómo aprende a evitar una trampa en el segundo episodio).
     * Recomendado si hay trampas desde el primer intento: **`A3`**, **`A7`** o **`A7_Lite`**.
     * Recomendado para máxima velocidad en CPU: **`A5`**.
   * **`Run Id`**: identificador único para la carpeta donde se guardarán las métricas (ej. `demo_a2_01`).
   * **`Consecutive Episodes`**: número de intentos seguidos sobre la misma escena.
4. Activa el botón **Gizmos** en la vista *Scene* (o *Game*) para ver en tiempo real el razonamiento espacial del agente.
5. Presiona **Play**.

### Opción B: Batería Procedural de 14 Escenarios (`Procedural_Evaluation.unity`)
Ideal para reproducir los experimentos del estudio o comparar variantes sobre semillas controladas:

1. Abre `Assets/Scenes/Procedural_Evaluation.unity`.
2. Selecciona el GameObject **`ProceduralExperimentRunner`**.
3. En el *Inspector*, elige el **`Preset`**:
   * `DevCalibration_Seed0`: corre `A0`–`A6` en `E1`–`E10` con semilla `0`.
   * `ValidationBlind_Full`: corre `A0`–`A6` en los 14 escenarios (`E1`–`E10` + `V1`–`V4`) sobre semillas `10, 11, 12`.
   * `Custom`: ejecuta exactamente las listas `Agents To Test`, `Scenarios To Test` y `Seeds To Test` que configures manualmente (por ejemplo, para probar solo `A7` y `A7_Lite` en `E8`).
4. Configura `Run Id` y `Run Notes`. Si una corrida larga se interrumpe, marca **`Resume Existing Run = true`** con el mismo `Run Id` para retomar exactamente desde el episodio faltante.
5. Presiona **Play**.

---

## 6. Interpretación de los Gizmos en Unity

Durante la ejecución, `CognitiveAgentXZ` dibuja sobre la escena los siguientes indicadores visuales (controlables con `showGizmos = true`):

| Color / Elemento | Significado |
| :--- | :--- |
| **Líneas amarillas** | Límites del cono de visión egocéntrico (`fovAngle = 110°`, `viewDistance = 24 m`). |
| **Celdas celestes en el suelo** | Nodos de la grilla de $1.0\text{ m}$ ya inspeccionados visualmente (sin oclusión). |
| **Línea y nodos verdes** | Trayectoria A\* suavizada (*String Pulling*) que está siguiendo el agente. |
| **Esfera de alambre magenta** | Entidad clasificada por `Q1` como útil (`PICKUP_ITEM` o `ENVIRONMENT_DEVICE`). |
| **Esfera de alambre gris** | Entidad clasificada por `Q1` como chatarra (`USELESS_SCRAP`, ignorada). |
| **Esfera de alambre roja** | Entidad clasificada por `Q1` como trampa peligrosa (`HAZARD_TRAP`, evitada). |
| **Cambio de color del objeto a verde** | Dispositivo fijo (`disableOnSuccess = false`) ya activado o almacenado con éxito. |

---

## 7. Dónde Ver Resultados y Trazas

Cada corrida crea una carpeta inmutable dentro de `server/results/runs/<run_id>/`:

* `benchmark_summary.csv`: tabla resumen con una fila por episodio (`success`, `termination_reason`, `spl`, distancia recorrida vs. óptima, tokens `Q1`/`Precond`/`Q2`, latencia, errores `Q1`, fallos y lotes).
* `episodes_log.jsonl`: registro completo en JSON por línea.
* `traces/`: traza paso a paso de cada evento cognitivo (observaciones, respuestas de `Q1`, evaluación de cada cláusula de `Q-Precond` y elección de `Q2`).
* `memory/`: archivos JSON con las reglas aprendidas por los agentes con memoria episódica (`A2`, `A6`, `A7`, `A7_Lite`).

Para auditar una corrida desde la terminal de `server/`:

```powershell
python audit_runs.py --run <run_id>
```