# GameModeTurbo — Especificación, Alcance y Reglas del Proyecto

> **Estado:** v1.1.0 — Rediseño visual táctico oscuro con barra lateral y empaquetado Release validado  
> **Fecha:** 2026-12-26  
> **Propósito de este documento:** Servir como contrato técnico y reglamento permanente de `GameModeTurbo`. Cualquier funcionalidad, cambio de configuración o decisión de arquitectura futura debe validarse contra los criterios definidos aquí.

---

## 1. Identidad y Propósito del Proyecto

**GameModeTurbo** es una aplicación de escritorio para Windows con interfaz gráfica pensada para ejecutarse antes de iniciar sesiones de juegos competitivos (**Valorant**, **Counter-Strike 2**, etc.).

Su objetivo es liberar la mayor cantidad posible de recursos reales del sistema (RAM, CPU, VRAM e I/O en segundo plano) de forma **segura, transparente y reversible**, buscando maximizar la estabilidad de *frametimes* y *1% lows* en un entorno competitivo de **1080p @ 240 Hz**.

---

## 2. Principios Rectores (Reglas de Oro)

1. **Zero-Touch Anti-Cheat:** Nunca interactuar bajo ningún concepto con procesos de juegos ni con servicios o drivers anti-cheat (especialmente Riot Vanguard / VAC).
2. **Reversibilidad Total:** Toda modificación sobre servicios de Windows o plan de energía debe guardarse previamente en un snapshot local (`state.json`) y poder revertirse en un solo clic (**Restaurar**).
3. **Transparencia y Control del Usuario:** Ningún proceso ni servicio se cierra o detiene si no figura explícitamente en la configuración visible del usuario. Debe existir siempre un modo simulación (**Dry-Run**).
4. **Sin Placebos ni Hacks Invasivos:** Se excluyen ediciones destructivas del Registro, drivers kernel propios, desactivación de protecciones del SO y vaciados forzados de *Standby List*.
5. **Huella Mínima:** La propia aplicación debe consumir recursos mínimos. El usuario debe poder cerrarla una vez aplicado el modo y reabrirla al terminar de jugar para restaurar el estado previo desde `state.json`.

---

## 3. Perfil de Hardware Objetivo y Diagnóstico Técnico

| Componente | Especificación |
| :--- | :--- |
| **CPU** | AMD Ryzen 7 5800X (8 núcleos / 16 hilos) |
| **GPU** | AMD Radeon RX 9060 XT |
| **RAM** | 16 GB DDR4-3600 en Dual Channel (slots A2/B2) |
| **Monitor** | 1080p @ 240 Hz |
| **Almacenamiento** | NVMe Kingston KC3000 (Valorant y CS2 instalados aquí) |

### ¿Dónde está el impacto real en este equipo?
Tanto Valorant como CS2 a **1080p @ 240 Hz** son títulos altamente dependientes de rendimiento por núcleo y estabilidad de memoria (*CPU-bound*). Con **16 GB de RAM**:
- La mayor ganancia real en *1% lows* y eliminación de *stuttering* proviene de **liberar RAM y VRAM reales** cerrando aplicaciones pesadas (navegadores con aceleración por hardware, launchers secundarios, IDEs/Docker y clientes de sincronización como OneDrive —activo en el equipo—).
- Evitar picos intermitentes de CPU y lectura/escritura en disco generados por servicios no críticos de Windows (indexación, actualizaciones, telemetría) ayuda a mantener *frametimes* planos durante la partida.

---

## 4. Alcance Funcional — Qué SÍ Tiene Permitido Tocar

### 4.1. Procesos de usuario (Lista configurable por categorías)
Solo se cerrarán procesos seleccionados explícitamente por el usuario:
- **Navegadores:** Chrome, Edge, Firefox, Brave, Opera, etc.
- **Launchers secundarios:** Epic Games Launcher, EA App, Ubisoft Connect, Battle.net, Xbox App, etc.  
  *Regla por perfil:* nunca cerrar el launcher requerido por el perfil activo (por ejemplo, **Steam** en perfil *Counter-Strike 2* o **Riot Client** en perfil *Valorant*).
- **Sincronización en la nube:** OneDrive, Dropbox, Google Drive (cierre ordenado y opción de relanzarlos al restaurar).
- **Productividad, desarrollo y multimedia opcionales:** Spotify, VS Code, Docker Desktop, Slack, Teams, Zoom, etc.
- **Overlays secundarios opcionales:** solo aquellos que el usuario decida cerrar explícitamente.

**Política de cierre:**
1. Intentar cierre ordenado (`CloseMainWindow`) con un tiempo de espera corto configurable.
2. Ejecutar cierre forzado (`Kill`) **únicamente** si el usuario habilitó esa opción, para evitar pérdida de trabajo o corrupción de datos.

### 4.2. Servicios de Windows temporales (Allowlist estricta y reversible)
Solo se podrán detener servicios que cumplan **ambas** condiciones: (a) estén dentro de la *allowlist* estricta y (b) estén actualmente en estado `Running`. Su estado previo se registra en `state.json` para volver a iniciarlos exactamente igual al restaurar:

| Servicio | Descripción | Estado por defecto en UI |
| :--- | :--- | :--- |
| `WSearch` | Windows Search (indexación de archivos) | Configurable |
| `wuauserv` | Windows Update | Configurable |
| `Spooler` | Cola de impresión | Configurable |
| `DiagTrack` | Telemetría y experiencias del usuario conectadas | Configurable |
| `SysMain` | SysMain (Superfetch) | **Desactivado por defecto** (requiere activación manual del usuario) |

> Ningún servicio fuera de esta *allowlist* podrá ser detenido por la aplicación.

### 4.3. Plan de Energía de Windows (`powercfg`)
- Leer y guardar el **GUID del plan de energía activo** antes de activar el Modo Turbo en `state.json`.
- Cambiar al plan elegido por el usuario (por ejemplo, *Alto rendimiento* o *Máximo rendimiento*).
- Restaurar el **GUID original** al ejecutar **Restaurar Estado**.

### 4.4. Interfaz Gráfica (UI) y Utilidades
- **Perfiles seleccionables:** *Valorant*, *Counter-Strike 2* y *Personalizado*.
- **Selector por categorías/elementos** con casillas y un editor simple de listas para agregar o quitar apps.
- **Acciones principales:**
  - **Simular (Dry-Run):** muestra exactamente qué se cerraría, qué servicios se pausarían y qué plan se aplicaría, sin realizar ningún cambio.
  - **Activar Modo Turbo:** ejecuta las acciones seleccionadas y guarda el snapshot en `state.json`.
  - **Restaurar Estado:** revierte servicios y plan de energía (y relanza apps opcionales si el usuario lo configuró).
- **Métricas de solo lectura (antes/después):** RAM libre/usada, cantidad de procesos cerrados, servicios pausados y plan de energía activo.
- **Panel de logs** con marca de tiempo para auditar cada acción.
- **Persistencia local:** configuración (`config.json`), snapshot de estado (`state.json`) y registros (`logs/`).

---

## 5. Restricciones Absolutas — Qué NO Tiene Permitido Tocar

### 5.1. Procesos de juegos y Anti-Cheats *(PROHIBIDO)*
- Prohibido abrir *handles* con permisos de escritura o control, leer o escribir memoria, inyectar DLLs, cambiar prioridad de CPU, afinidad de núcleos o suspender hilos de:
  - `VALORANT-Win64-Shipping.exe`, `VALORANT.exe`, `RiotClientServices.exe`
  - `cs2.exe`, `steam.exe` (en perfil CS2)
  - Cualquier otro ejecutable de videojuego.
- Prohibido detener, reiniciar, modificar tipo de inicio o alterar servicios/drivers anti-cheat: `vgc`, `vgk` (Riot Vanguard), `EasyAntiCheat`, `BEService`, `FACEIT`, etc.

### 5.2. Núcleo de Windows, Seguridad y Red *(PROHIBIDO)*
- Prohibido cerrar o detener procesos/servicios críticos del sistema operativo:
  - `System`, `smss`, `csrss`, `wininit`, `winlogon`, `services`, `lsass`, `svchost` genéricos, `dwm`, `explorer` (por defecto).
  - Servicios de red y núcleo: `RpcSs`, `Dhcp`, `Dnscache`, `NlaSvc`, `Netman`, `BFE`, `mpssvc` (Firewall).
  - Seguridad / Antivirus: `WinDefend`, `SecurityHealthService` (Microsoft Defender).

### 5.3. Drivers, GPU, Audio y Periféricos *(PROHIBIDO)*
- Prohibido tocar drivers o servicios base de **AMD Radeon**.
- Prohibido detener servicios de audio de Windows: `Audiosrv`, `AudioEndpointBuilder`.
- Prohibido cerrar por defecto software de periféricos (mouse, teclado, auriculares que gestionen DPI, *polling rate* o ecualización), salvo exclusión/selección manual consciente del usuario.

### 5.4. Cambios Permanentes o Riesgosos del Sistema *(PROHIBIDO)*
- Prohibido modificar el **Registro de Windows** (nada de "tweaks" de latencia, deshabilitar mitigaciones de CPU ni alterar HPET/BCD/timers).
- Prohibido instalar drivers kernel o ejecutar herramientas externas opacas.
- Prohibido forzar vaciado de *Standby List* o invocar `EmptyWorkingSet` sobre procesos ajenos o del sistema.
- Prohibido tocar voltajes, frecuencias, overclock/undervolt o curvas de ventiladores (responsabilidad exclusiva de BIOS / AMD Adrenalin).
- Prohibido borrar archivos del usuario (la app no es un limpiador de disco).

---

## 6. Lista Protegida Inmutable (*Hardcoded Safeguards*)

Como regla obligatoria de arquitectura, el motor (`Core`) debe incluir una ***denylist* inmutable compilada en el código** (no modificable ni sobreescribible desde `config.json`). Esta lista protegerá como mínimo:
- Procesos críticos del kernel y sesión de Windows (`System`, `smss`, `csrss`, `wininit`, `winlogon`, `services`, `lsass`, `dwm`, `explorer`, `svchost`, etc.).
- Anti-cheats y procesos relacionados (`vgc`, `vgk`, `vgtray`, `EasyAntiCheat`, `BEService`, `FACEIT`).
- Servicios de red, seguridad y audio (`RpcSs`, `Dhcp`, `Dnscache`, `NlaSvc`, `Netman`, `BFE`, `mpssvc`, `WinDefend`, `SecurityHealthService`, `Audiosrv`, `AudioEndpointBuilder`).
- Juegos objetivo y el propio proceso `GameModeTurbo`.

Incluso si el usuario edita manualmente `config.json` para incluir alguno de estos nombres, el motor debe rechazar la acción y registrar el bloqueo en el log.

---

## 7. Arquitectura, Permisos y Stack Tecnológico

### Stack confirmado
- **Stack seleccionado:** **C# (.NET 8 LTS + WPF)**
  - Nativo de Windows, interfaz moderna, muy liviano en memoria y CPU.
  - Acceso directo y seguro a `ServiceController`, `Process` y `powercfg`.
  - Tipado fuerte ideal para implementar los guardrails de seguridad y pruebas unitarias.
  - Fácil de compilar como ejecutable único (`.exe`).
- **Estado del entorno:** `.NET 8 SDK` (`8.0.428`) instalado y verificado mediante `dotnet --list-sdks`.

### Modelo de permisos (UAC)
- Detener servicios de Windows y cambiar el plan de energía con `powercfg` requiere privilegios de **Administrador**.
- La aplicación deberá solicitar elevación de forma limpia y transparente al iniciar (o permitir operar en un modo limitado sin permisos de administrador donde únicamente cierre procesos del usuario).

### Estructura actual del proyecto
```text
GameModeTurbo/
├── PROYECT.md                              # Este documento (alcance y reglas)
├── README.md                               # Guía de uso y compilación
├── GameModeTurbo.lnk                       # Acceso directo al ejecutable Release
├── .gitignore                              # Exclusiones de compilación y estado local
├── GameModeTurbo.sln                       # Solución de .NET 8
├── release/
│   └── GameModeTurbo.exe                   # Ejecutable único Release (win-x64)
├── src/
│   ├── GameModeTurbo.Core/                 # Motor, guardrails inmutables y adaptadores
│   │   ├── Abstractions/                   # Contratos mockeables de procesos, servicios, energía y stores
│   │   ├── Engine/                         # TurboEngine (Dry-Run, activación y restauración)
│   │   ├── Models/                         # AppConfig, TurboState, ActionLogEntry, ExecutionResults
│   │   ├── Persistence/                    # JsonConfigStore, JsonStateStore (atómico), FileActionLogSink
│   │   ├── Platform/                       # Adaptadores Windows + PowerPlanParser
│   │   └── Security/                       # ProtectedGuardrails (denylist/allowlist inmutables)
│   └── GameModeTurbo.UI/                   # Aplicación WPF (.exe: GameModeTurbo) en tema oscuro
│       ├── Services/                       # UacElevationService (reinicio elevado opcional)
│       └── ViewModels/                     # ObservableObject, CategoryItemViewModel, ServiceItemViewModel
└── tests/
    └── GameModeTurbo.Tests/                # Pruebas unitarias xUnit (seguridad, parser, motor, queries y stores)
```

---

## 8. Hoja de Ruta por Fases (Roadmap)

- **Fase 0 (Completada):** Definición de alcance, reglas, hardware objetivo y límites (`PROYECT.md`).
- **Fase 1 (Completada):** Confirmación del stack C# (.NET 8 LTS + WPF), instalación del SDK, esqueleto de solución (`Core`, `UI`, `Tests`), guardrails inmutables iniciales, shell WPF y pruebas unitarias.
- **Fase 2 (Completada):** Implementación del motor `Core` (gestor de procesos Zero-Touch, servicios reversibles en allowlist, planes de energía con `powercfg`, modo **Dry-Run**, snapshot atómico en `state.json`, logs en disco y pruebas unitarias).
- **Fase 3 (Completada):** Interfaz gráfica completa en tema oscuro (métricas en vivo, elevación UAC opcional, casillas por categoría/servicio, editor de procesos validado contra guardrails, selector de plan de energía, logs y pestaña de seguridad/guardrails).
- **Fase 4 (Completada):** Validación real en *Dry-Run* (`--dry-run-check`), smoke test de UI (`--smoke-test`), empaquetado final `Release` en ejecutable único (`release/GameModeTurbo.exe`), acceso directo (`GameModeTurbo.lnk`) y guía de uso (`README.md`).

---

## 9. Checklist de Cumplimiento (Criterios de Revisión)

Antes de aprobar cualquier nueva funcionalidad o cambio en el proyecto, verificar:

- [x] ¿Toca algún proceso de juego o servicio/driver anti-cheat? *(Verificado: **NO** — cubierto por `ProtectedGuardrails` y tests)*
- [x] ¿El elemento a cerrar/detener pasa por la *denylist* inmutable del `Core`? *(Verificado: **SÍ** — fail-closed en UI, Engine y adaptadores Windows)*
- [x] Si modifica un servicio o plan de energía, ¿guarda el estado previo en `state.json` y lo revierte al restaurar? *(Verificado: **SÍ** — escritura atómica y restauración parcial segura)*
- [x] ¿Se respeta y muestra en el modo **Dry-Run** antes de ejecutar cambios reales? *(Verificado: **SÍ** — botón en UI, `--dry-run-check` y test sin mutaciones)*
- [x] ¿Evita modificaciones al Registro, vaciados de *Standby List*, overclock y drivers kernel? *(Verificado: **SÍ**)*
- [x] ¿Deja registro claro con marca de tiempo en el log? *(Verificado: **SÍ** — `logs/gamemodeturbo-YYYY-MM-DD.log` y crash logs)*
- [x] ¿Mantiene un consumo mínimo de CPU/RAM mientras corre o se cierra limpiamente? *(Verificado: **SÍ** — ejecutable único `win-x64` ~532 KB)*
