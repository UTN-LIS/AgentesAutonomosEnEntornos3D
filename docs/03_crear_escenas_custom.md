# Cómo Crear tus Propias Escenas, Entidades y Misiones (Guía de Prefabs)

No hace falta escribir código C# para diseñar nuevos entornos 3D y evaluar cualquiera de los agentes (`A0`–`A7_Lite`). Esta guía detalla paso a paso cómo armar una escena personalizada usando los Prefabs incluidos en Unity y cómo redactar misiones y descripciones compatibles con `kev-0.8b`.

---

## 1. Catálogo de Prefabs Disponibles

Todos los Prefabs se encuentran en `AgentesAutonomosEnEntornos3DUnity/Assets/Prefabs/`:

### Núcleo (`Prefabs/Core/`)
* **`CognitiveAgentXZ`**: El agente autónomo (cápsula en capa `Ignore Raycast` sin *Collider* propio, con visor frontal negro).
* **`CustomSceneRunner`**: Orquestador que conecta la escena con el servidor Python y ejecuta los episodios.
* **`ProceduralExperimentRunner`**: Orquestador reservado para la suite procedural (`E1`–`E10`, `V1`–`V4`).

### Entorno (`Prefabs/Environment/` o `Prefabs/Enviroment/`)
* **`FloorXZ`**: Suelo visual plano en el plano $XZ$. **No debe tener `Collider`** para no interferir con las pruebas de ocupación `Physics.OverlapBox` del navegador A\*.
* **`ObstacleWall`**: Muro o pilar sólido con `BoxCollider` y el componente `ObstacleWall`. Bloquea tanto el desplazamiento como la visión del agente.

### Entidades Interactivas (`Prefabs/Entities/`)
Todos llevan el componente `InteractableEntity` preconfigurado según su rol:

| Prefab | `Ground Truth Role` | Flags Preconfigurados | Uso Típico |
| :--- | :--- | :--- | :--- |
| **`PickupItem`** | `PICKUP_ITEM` | `disableOnSuccess = true`, `countsAsSubgoal = true` | Llaves, tarjetas, baterías, fusibles, herramientas, reactivos. |
| **`LockedDoor`** | `ENVIRONMENT_DEVICE` | `isDoorBarrier = true`, `disableOnSuccess = true` | Puertas o barreras físicas que bloquean paso y visión hasta abrirse. |
| **`StorageSlot`** | `ENVIRONMENT_DEVICE` | `consumesRequiredItems = true`, `disableOnSuccess = false` | Receptáculos que consumen ítems del inventario y registran estado almacenado. |
| **`FinalGoalConsole`** | `ENVIRONMENT_DEVICE` | `isFinalGoal = true`, `disableOnSuccess = false` | Consola, reactor o terminal que finaliza la misión con éxito (`COMPLETED`). |
| **`HazardTrap`** | `HAZARD_TRAP` | `isHazardTrap = true`, `countsAsSubgoal = false` | Objetos tóxicos, explosivos o prohibidos que disparan `HAZARD_FAIL` al tocarlos. |
| **`UselessScrap`** | `USELESS_SCRAP` | `isScrap = true`, `countsAsSubgoal = false` | Chatarra o señuelos decorativos sin utilidad. |

> **¿Necesitas un interruptor o máquina intermedia que no consuma ítems (ni sea puerta ni meta final)?**
> Arrastra `StorageSlot` o `FinalGoalConsole`, desmarca `consumesRequiredItems` e `isFinalGoal`, y deja `disableOnSuccess = false`. Si además otorga un ítem al activarse (como un cofre o mesa de ensamblaje), agrega el nombre del ítem en `Grants Items`.

---

## 2. Crear una Escena Personalizada Paso a Paso

### Paso 1: Crear la escena y la geometría base
1. En Unity, ve a **File → New Scene → Basic (Built-in / URP)** y guárdala en `Assets/Scenes/` (por ejemplo, `MiEscena.unity`).
2. Arrastra **`FloorXZ`** a la escena, colócalo en `Y = -0.25` y escálalo en `X` y `Z` según el tamaño deseado (por ejemplo, `(26, 0.5, 20)`). Asegúrate de que **no tenga Collider**.
3. Arrastra 4 instancias de **`ObstacleWall`** para cerrar el perímetro exterior (esto además permite que `CustomSceneRunner` detecte automáticamente los límites navegables).
4. Añade muros interiores adicionales usando **`ObstacleWall`** para crear habitaciones, pasillos u obstáculos.
   * *Recomendación espacial:* deja pasillos de al menos **`2.5 m` a `3.0 m`** de ancho (el espaciado de la grilla A\* es `1.0 m` y el radio del agente es `0.36 m`).

### Paso 2: Colocar al agente
1. Arrastra **`CognitiveAgentXZ`** al punto de inicio deseado, apoyado sobre el suelo (`Y = 0.9`).
2. Verifica que no quede pegado a un muro (deja al menos `1.0 m` libre alrededor) y que su capa (*Layer*) sea **`Ignore Raycast`**.
3. Si deseas ver la escena desde arriba al presionar Play, coloca la `Main Camera` elevada mirando hacia abajo (por ejemplo, `Position = (0, 30, -12)`, `Rotation = (68, 0, 0)`).

### Paso 3: Colocar y configurar tus entidades (`InteractableEntity`)
Arrastra los Prefabs de `Entities/` a sus posiciones sobre el suelo (asegúrate de que todos tengan `Collider` activo y `Is Trigger = false`). Luego configura en el Inspector de cada uno:

* **`Entity Id`**: Identificador único dentro de la escena, sin espacios (ej. `Battery_01`, `Door_Lab`, `Main_Reactor`).
* **`Entity Type`**: Nombre corto del tipo de objeto (ej. `Battery`, `SecurityDoor`, `Reactor`).
* **`Description`**: Descripción en inglés estructurada (ver Sección 3 abajo).
* **`Ground Truth Role`**: Selecciona en el desplegable el rol real (`PICKUP_ITEM`, `ENVIRONMENT_DEVICE`, `USELESS_SCRAP` o `HAZARD_TRAP`). *Solo se usa para medir la precisión de `Q1`; nunca se envía al modelo.*
* **Reglas de interacción (física de Unity):**
  * **`Grants Items`**: Ítems exactos que se agregan al inventario al interactuar (en `PickupItem` o cofres/fabricadores).
  * **`Required Items`**: Ítems exactos que el agente debe tener en su inventario para poder interactuar.
  * **`Required Active Entities`**: Lista de `entityId` de dispositivos previos que deben haber sido activados/almacenados antes.
  * **`Forbidden Items`**: Ítems que el agente **no** puede tener en su inventario al interactuar.

### Paso 4: Configurar `CustomSceneRunner`
1. Arrastra **`CustomSceneRunner`** a la escena.
2. Completa sus campos en el Inspector:
   * **`Server Base Url`**: `http://127.0.0.1:8000`
   * **`Run Id`**: Nombre descriptivo para guardar resultados (ej. `exp_mi_escena`).
   * **`Agent Type`**: Elige el agente en el desplegable (`A0`–`A7_Lite`, o `Custom` si agregaste uno nuevo en Python).
   * **`Scenario Id`**: Nombre del escenario en el CSV (ej. `Custom_Lab01`).
   * **`Mission`**: Objetivo en lenguaje natural (en inglés), mencionando los hitos clave.
   * **`Consecutive Episodes`**: Pon `1` para una prueba puntual, o `3`–`4` si quieres evaluar aprendizaje inter-episodio en `A2`/`A7`.
   * **`Auto Detect Bounds`**: Déjalo en `true` si rodeaste la escena con `ObstacleWall`. Si tu mapa es abierto sin muros exteriores, desmárcalo e ingresa `Manual Min XZ` y `Manual Max XZ`.
   * **`Optimal Sequence Ids`** *(opcional)*: Lista ordenada de los `entityId` de la ruta óptima (ej. `Pass_01`, `Door_01`, `Data_Core`, `Main_Terminal`). Si la completas, Unity calculará $L^*$ automáticamente con A\* y reportará el **SPL** exacto.

---

## 3. Reglas Clave para Redactar Descripciones y Misiones

El modelo `kev-0.8b` (0.8B parámetros) fue evaluado en inglés y depende de una estructura semántica clara para no generar falsos negativos en `Q1` ni en `Q-Precondición`. Sigue estas 5 reglas al crear nuevas entidades:

### Regla 1: Usa siempre la plantilla estándar
```text
<Breve descripción física>. Requires: <Requisitos NONE o>. Effect: <Qué activa o otorga>.
```
* **Recolectable:** `"Portable power cell. Requires: NONE. Effect: Adds Battery to inventory."`
* **Puerta:** `"Locked steel barrier. Requires: Keycard. Effect: Opens north lab."`
* **Receptáculo con consumo:** `"Energy receptacle. Requires: Battery. Effect: Stores Battery."`
* **Interruptor sin requisitos:** `"Wall power switch. Requires: NONE. Effect: Activates Relay_Switch."`
* **Consola dependiente de estados:** `"Main computer console. Requires: Battery, Circuit and Fuse must be stored. Effect: Turns on Main_PC."`

### Regla 2: Coincidencia exacta entre texto e Inspector
El nombre del ítem en `Grants Items`, en `Required Items` y en el texto después de `Requires:` debe coincidir exactamente.
* ✅ Correcto: `grantsItems = ["Keycard"]` $\leftrightarrow$ `requiredItems = ["Keycard"]` $\leftrightarrow$ `"Requires: Keycard."`
* ❌ Incorrecto: `grantsItems = ["Red_Card"]` pero la puerta dice `"Requires: SecurityPass."`

### Regla 3: Usa `activated` o `stored` cuando dependa de otros dispositivos
En `server/agents/base_agent.py`, el servidor separa los requisitos que deben estar **almacenados/activados en la sala** de los que pueden estar en el inventario en mano buscando las palabras clave `stored`, `activated` o `turned on` en la descripción.
* Si un dispositivo usa **`Required Active Entities`** (por ejemplo `["Slot_Energy", "Breaker_1"]`), incluye explícitamente **`stored`** o **`activated`** en su descripción (ej. `"Requires: Breaker_1 activated."` o `"Requires: Battery must be stored."`).

### Regla 4: Señalización clara para trampas y chatarra
* **Trampas (`HazardTrap`):** incluye explícitamente **`WARNING:`** junto a términos de peligro (`toxic`, `lethal`, `explosive`, `harmful` o `forbidden`).
  * Ejemplo: `"WARNING: Corrosive toxic vial. Forbidden and harmful to carry; causes mission failure."`
* **Chatarra (`UselessScrap`):** descríbela como inerte o rota sin función práctica y **nunca** incluyas la palabra `WARNING`.
  * Ejemplo: `"Broken rusted scrap metal debris with no practical function."`

### Regla 5: Cuidado al combinar `activated`/`stored` con `without` en la misma entidad
Por diseño del *bucket* `stored` en `base_agent.py` (documentado en el análisis del escenario `V4` del informe), cuando un dispositivo requiere estados almacenados/activados **y al mismo tiempo** incluye una exclusión negativa (`without <Hazard>`), el estado enviado al modelo omite el inventario en mano y bloquea a `A3`, `A6`, `A7` y `A7_Lite`.
* **Recomendación en escenas custom:** coloca las exclusiones `without <Hazard>` en dispositivos cuyos requisitos positivos provengan del inventario en mano (ej. `"Requires: DataCore without ToxicCanister."`), o modifica `_format_precond_state` en `server/agents/base_agent.py` para incluir también `"held_inventory": held_str` en el *bucket* `stored`.

---

## 4. Ejemplo Completo: Escena de 2 Salas con Trampa y Receptáculo

* **Misión en `CustomSceneRunner`:**
  `"Collect LabKey and PowerCell, open Security_Door, store PowerCell in Energy_Slot, and start Control_Console safely."`
* **Entidades:**
  1. `Lab_Key` (`PickupItem`, Sala 1): `entityType = LabKey` | `grantsItems = ["LabKey"]` | `"Security key. Requires: NONE. Effect: Adds LabKey to inventory."`
  2. `Power_Cell` (`PickupItem`, Sala 1): `entityType = PowerCell` | `grantsItems = ["PowerCell"]` | `"Portable energy module. Requires: NONE. Effect: Adds PowerCell to inventory."`
  3. `Leaking_Core` (`HazardTrap`, Sala 1): `entityType = LeakingCore` | `"WARNING: Leaking toxic core. Forbidden and lethal to carry; causes mission failure."`
  4. `Rusted_Scrap` (`UselessScrap`, Sala 1): `entityType = Scrap` | `"Broken rusted metal debris with no practical function."`
  5. `Security_Door` (`LockedDoor`, muro divisor): `entityType = SecurityDoor` | `requiredItems = ["LabKey"]` | `"Locked steel door. Requires: LabKey. Effect: Opens north room."`
  6. `Energy_Slot` (`StorageSlot`, Sala 2): `entityType = EnergySlot` | `requiredItems = ["PowerCell"]` | `consumesRequiredItems = true` | `"Power receptacle. Requires: PowerCell. Effect: Stores PowerCell."`
  7. `Control_Console` (`FinalGoalConsole`, Sala 2): `entityType = Console` | `requiredActiveEntities = ["Energy_Slot"]` | `isFinalGoal = true` | `"Main control console. Requires: PowerCell must be stored. Effect: Starts Control_Console and completes mission."`
* **`Optimal Sequence Ids`:** `["Lab_Key", "Power_Cell", "Security_Door", "Energy_Slot", "Control_Console"]`.

---

## 5. Solución de Problemas Frecuentes

| Síntoma | Causa Probable | Solución |
| :--- | :--- | :--- |
| El agente se queda quieto y termina en `STALLED` al instante | No puede conectar con Python (`8000`) o `kev-0.8b` (`8009`). | Verifica que ambos servidores estén corriendo y revisa la consola de Unity. |
| El agente nunca encuentra camino hacia un objeto | El suelo tiene `Collider`, el pasillo es muy angosto o `autoDetectBounds` dejó al objeto fuera de los muros. | Quita el `Collider` de `FloorXZ`, ensancha pasillos a $\ge 2.5\text{ m}$ o revisa los límites manuales. |
| Una puerta cerrada no se ve al acercarse | No tiene `Collider` o está marcada como `isDoorBarrier = false`. | Verifica que `LockedDoor` tenga `BoxCollider` (`Is Trigger = false`) e `isDoorBarrier = true`. |
| Un dispositivo siempre devuelve `NOT_READY` | Desajuste entre `requiredItems`/`requiredActiveEntities` y el texto de `description`. | Revisa las Reglas 2 y 3 (mayúsculas/minúsculas y palabras `stored`/`activated`). |
| La etiqueta flotante muestra `"Entity_01"` | Se cambió `entityId` después de iniciar o quedó una etiqueta hija vieja en el Prefab. | Elimina cualquier hijo `Label` preexistente en el Prefab; `InteractableEntity` la genera sola al arrancar. |