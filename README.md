# Agentes Autónomos Embebidos en Entornos 3D con Modelos de Decisión Pequeños (0.8B) en CPU

Plataforma experimental de código abierto y repositorio oficial del trabajo de investigación sobre arquitecturas cognitivas para agentes autónomos en entornos tridimensionales operados mediante modelos compactos de decisión (*System 1*, `kev-0.8b`), ejecutados **100% en CPU sin GPU dedicada**.

El repositorio integra en un único entorno reproducible:
* Un **servidor cognitivo modular en Python (`FastAPI`)** que implementa **10 arquitecturas de agentes (`A0`–`A7_Lite`)** sobre un bucle *Event-Driven ReAct*.
* Un **proyecto limpio en Unity `6000.4.3f1`** con motor propio de navegación continua sobre el plano $XZ$ (**A\*** de 8 direcciones + *String Pulling* + exploración por fronteras, sin `NavMesh`).
* Un **sistema de Prefabs listos para arrastrar** que permite construir escenarios, entidades y misiones personalizadas sin escribir código C#, junto con la **suite procedural de 14 escenarios** del estudio.
* Los **conjuntos de datos finales** de los 600 episodios de validación ciega.

---

## Resumen de Resultados Principales (600 Episodios Ciegos)

Evaluado íntegramente en CPU (Intel Core i5-11400, 16 GB RAM) sobre 14 escenarios (10 estructuras base `E1`–`E10` y 4 escenarios inéditos `V1`–`V4`) con semillas ciegas (`10, 11, 12`):

* **Mejor generalización global (`A2` — Memoria Episódica con *Rollback*):** **83.3% de éxito** (+18.3 pp sobre `A0`, McNemar $p=0.0010$), **SPL medio de 0.785** (Wilcoxon $p=0.0031$) y **95.2% de éxito (20/21)** en escenarios completamente nuevos (`V1`–`V4`).
* **Cero fallos por peligro (`A3`, `A6`, `A7`, `A7_Lite`):** **0 `HAZARD_FAIL`** en 60 episodios y **100% de éxito en 13 de 14 escenarios** (`A7` alcanzó **0 errores perceptuales `Q1`** y **SPL 0.947** en `E1`–`E10`).
* **Mínima latencia y consumo (`A5` — Compresión Extrema):** redujo **-47.3% los tokens** y **-36.1% la latencia** respecto a `A0`, logrando la mayor eficiencia cognitiva (`0.317 SPL / 1000 tokens`).
* **Compresión selectiva sin pérdida de éxito (`A7_Lite`):** recortó **-20.9% los tokens** y **-19.5% la latencia** frente a `A7` manteniendo la misma tasa de éxito (`80.0%`) y `0` fallos por peligro.

---

## Estructura del Repositorio

```text
.
├── README.md                              # Este archivo
├── .gitignore                             # Reglas unificadas (Unity + Python + corridas locales)
├── .gitattributes                         # Normalización de saltos de línea (LF)
├── data/                                  # Datasets congelados de la validación ciega (600 eps)
├── docs/                                  # Documentación técnica y guías paso a paso
│   ├── 01_arquitectura_y_codigo.md        # Flujo cognitivo, mapa de scripts y código vs. modelo
│   ├── 02_guia_de_uso_unity.md            # Instalación, puesta en marcha, Gizmos y resultados
│   ├── 03_crear_escenas_custom.md         # Creación de escenas con Prefabs, entidades y misiones
│   └── 04_extender_agentes_y_escenarios.md# Cómo programar nuevos agentes (A8+) y escenarios
├── server/                                # API cognitiva en Python 3.11.9 (FastAPI)
│   ├── main.py                            # Endpoints HTTP (/start_run, /plan_goal, /end_episode)
│   ├── config.py                          # Puertos, URL de KEV y parámetros espaciales
│   ├── inference.py                       # Cliente HTTP para /v1/systemone y conteo de tokens
│   ├── schemas.py                         # Contratos Pydantic (Unity <-> Python)
│   ├── memory_store.py                    # Memoria episódica con pesos y rollback automático
│   ├── metrics_logger.py                  # Guardado inmutable (CSV, JSONL y trazas JSON)
│   ├── audit_runs.py                      # Auditoría y diagnóstico de corridas por consola
│   ├── requirements.txt                   # Dependencias mínimas del servidor
│   └── agents/
│       ├── __init__.py                    # Registro de los 10 agentes (A0..A7_Lite)
│       ├── base_agent.py                  # Línea base A0 (Q1 + Q-Precond + Q2)
│       └── variants.py                    # Variantes A1a..A7_Lite
└── AgentesAutonomosEnEntornos3DUnity/     # Proyecto Unity 6000.4.3f1 (namespace EmbodiedSLM)
    ├── Assets/
    │   ├── Materials/                     # Materiales base para entidades y entorno
    │   ├── Prefabs/                       # Agente, Runners, Suelo, Muros y Entidades listas
    │   ├── Scenes/
    │   │   ├── Sandbox_PrefabDemo.unity   # Escena de ejemplo armada con Prefabs
    │   │   └── Procedural_Evaluation.unity# Matriz procedural completa (E1–E10, V1–V4)
    │   └── Scripts/EmbodiedSLM/           # Scripts C# (navegación A*, FOV, cliente HTTP, runners)
    ├── Packages/
    └── ProjectSettings/
```

---

## Requisitos

* **Python:** `3.11.9`
* **Unity:** `6000.4.3f1` (vía Unity Hub)
* **Motor de decisión local:** [`kev-0.8b`](https://github.com/jaredpalmer/kev) ejecutándose en `http://127.0.0.1:8009/v1/systemone`
* **Hardware:** Ejecutable 100% en CPU (referencia: Intel Core i5-11400, 16 GB RAM, Windows x64, sin GPU dedicada).

---

## Inicio Rápido (5 Minutos)

### 1. Levantar el motor `kev-0.8b`
Inicia el servidor local de `kev-0.8b` en el puerto `8009`.

### 2. Iniciar el servidor cognitivo en Python
```powershell
cd server
python -m venv venv
.\venv\Scripts\Activate.ps1        # En Linux/macOS: source venv/bin/activate
pip install -r requirements.txt
python main.py
```
El servidor quedará escuchando en `http://127.0.0.1:8000`. Puedes comprobar los agentes disponibles abriendo `http://127.0.0.1:8000/agents`.

*(Para apuntar a otro puerto o modelo sin editar `server/config.py`, define las variables de entorno `KEV_URL`, `KEV_MODEL` o `KEV_TIMEOUT_SECONDS` en la misma terminal antes de ejecutar `python main.py`.)*

### 3. Ejecutar en Unity
1. Abre `AgentesAutonomosEnEntornos3DUnity/` desde Unity Hub con **Unity `6000.4.3f1`**.
2. **Probar escena con Prefabs:** abre `Assets/Scenes/Sandbox_PrefabDemo.unity`, selecciona **`CustomSceneRunner`**, elige el agente en el desplegable **`Agent Type`** (ej. `A2`, `A3` o `A7_Lite`), activa **Gizmos** y presiona **Play**.
3. **Reproducir evaluación procedural:** abre `Assets/Scenes/Procedural_Evaluation.unity`, selecciona **`ProceduralExperimentRunner`**, elige un `Preset` (o `Custom`) y presiona **Play**.

---

## Variantes de Agentes Disponibles

| ID | Estrategia Cognitiva | Perfil de Uso Recomendado |
| :--- | :--- | :--- |
| **`A0`** | Línea base (`Q1` + `Q-Precond` atómica + `Q2` con puente semántico) | Control experimental |
| **`A1a`** | Coordenadas cartesianas crudas $(x, z)$ en `Q2` | Estudio de ablación espacial |
| **`A1b`** | Distancias A\* + lotes multi-meta (2 recolectables a $\le 7.5\text{ m}$) | Logística multi-sala sin trampas letales |
| **`A2`** | Memoria episódica persistente con *rollback* ante regresiones | **Entornos abiertos, vocabulario desconocido o tareas repetitivas** |
| **`A3`** | Ontología por uso físico (*affordances*), cabezal de seguridad y negaciones afirmativas | **Entornos de seguridad crítica (trampas letales y semántica implícita)** |
| **`A4`** | Doble cabezal causal (`causal_stage` + `decision`) en `Q2` | Estudio de ablación causal |
| **`A5`** | Compresión extrema de prompts JSON | **Hardware muy limitado o mínima latencia en CPU** |
| **`A6`** | Híbrido completo (`A1b + A2 + A3 + A4`) | Estudio de saturación de contexto |
| **`A7`** | Síntesis post-hoc (`Q1` amplio + `A3` + `A1b` + `A2`, sin `A4`) | Máxima precisión perceptual (`Q1_Err = 0`, SPL `0.947` en `E1`–`E10`) |
| **`A7_Lite`** | Compresión selectiva de `A7` (`Q1` 1-cabezal de 4 clases + `Q2` limpio) | Compromiso entre seguridad cero-trampas y menor latencia que `A7` |

---

## Guías y Documentación Detallada

Toda la documentación técnica se encuentra organizada en la carpeta `docs/`:

1. **[Arquitectura y Estructura del Código (`docs/01_arquitectura_y_codigo.md`)](docs/01_arquitectura_y_codigo.md)**
   Explica el protocolo HTTP Unity $\leftrightarrow$ Python $\leftrightarrow$ `kev-0.8b`, el mapa completo de archivos, el pipeline `Q1` / `Q-Precond` / `Q2`, los motivos de finalización y la tabla exacta de qué decide el código determinista frente al modelo.
2. **[Guía Paso a Paso de Uso en Unity (`docs/02_guia_de_uso_unity.md`)](docs/02_guia_de_uso_unity.md)**
   Instrucciones completas de instalación, configuración de ambas escenas (`Sandbox_PrefabDemo` y `Procedural_Evaluation`), lectura de *Gizmos* en tiempo real y auditoría de métricas/trazas con `audit_runs.py`.
3. **[Cómo Crear Escenas Custom con Prefabs (`docs/03_crear_escenas_custom.md`)](docs/03_crear_escenas_custom.md)**
   Tutorial práctico para armar mapas propios arrastrando Prefabs, configurar `InteractableEntity` y `CustomSceneRunner`, redactar descripciones y misiones compatibles con `kev-0.8b` y resolver errores comunes.
4. **[Guía de Extensión: Nuevos Agentes y Escenarios (`docs/04_extender_agentes_y_escenarios.md`)](docs/04_extender_agentes_y_escenarios.md)**
   Cómo crear una nueva variante heredando de `BaseCognitiveAgent` (y probarla en Unity usando `Agent Type = Custom` sin recompilar C#), cómo ampliar `ScenarioCatalog.cs` y cómo conectar otros motores *System 1*.

---

## Autoría y Contexto Académico

* **Autor:** Scrosati Emanuel Genaro
* **Institución:** Universidad Tecnológica Nacional — Facultad Regional de Córdoba (UTN-FRC)
* **Motor de inferencia base:** [`jaredpalmer/kev`](https://github.com/jaredpalmer/kev) (`kev-0.8b`)