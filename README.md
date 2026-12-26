# GameModeTurbo v1.0

Aplicación de escritorio para Windows (C# / .NET 8 LTS + WPF) diseñada para ejecutarse antes de jugar títulos competitivos (**Valorant**, **Counter-Strike 2**, etc.), liberando recursos reales del sistema de forma **segura, transparente y reversible**.

## Cómo abrirla

- Doble clic en **`GameModeTurbo.lnk`** (en la raíz de esta carpeta), o directamente en **`release\GameModeTurbo.exe`**.
- **Modo estándar (sin Admin):** cierra procesos de usuario configurados y consulta métricas.
- **Modo completo (Administrador / UAC):** usá el botón **Reiniciar como Admin (UAC)** dentro de la app para habilitar también la pausa/restauración temporal de servicios de Windows y el cambio de plan de energía (`powercfg`).

## Flujo recomendado antes de jugar

1. Elegí tu perfil (**Valorant**, **Counter-Strike 2** o **Personalizado**).
2. Hacé clic en **Simular (Dry-Run)** para ver exactamente qué se cerraría, qué servicios se pausarían y si cambiaría el plan de energía (sin aplicar cambios).
3. Revisá o ajustá categorías, procesos y servicios desde las pestañas **Procesos** y **Servicios y Energía**.
4. Hacé clic en **Activar Modo Turbo** (se guarda un snapshot previo en `state.json`).
5. Podés dejar la app abierta o cerrarla mientras jugás.
6. Al terminar, abrí la app y hacé clic en **Restaurar Estado** para volver a iniciar los servicios pausados y restaurar tu plan de energía original.

## Garantía Zero-Touch Anti-Cheat

Las reglas inmutables definidas en [PROYECT.md](PROYECT.md) están compiladas en el motor (`ProtectedGuardrails`) y **no se pueden desactivar** editando `config.json`:

- Nunca lee memoria, modifica handles, prioridades ni afinidad de juegos o anti-cheats (`vgc`, `vgk`, `vgtray`, `EasyAntiCheat`, `BEService`, `VALORANT-Win64-Shipping`, `cs2`, etc.).
- Respeta automáticamente el launcher del perfil activo (**Riot Client** en *Valorant*, **Steam** en *Counter-Strike 2*).
- Solo puede pausar temporalmente los 5 servicios de la *allowlist* estricta (`WSearch`, `wuauserv`, `Spooler`, `DiagTrack`, y `SysMain` desactivado por defecto).
- Sin modificaciones al Registro, sin drivers kernel y sin vaciados forzados de *Standby List*.

## Archivos generados en `release\`

- `config.json`: tu configuración, categorías, lista de procesos, servicios habilitados y plan de energía destino.
- `state.json`: snapshot temporal del estado previo (solo existe mientras el Modo Turbo está activo o si quedan servicios pendientes por restaurar).
- `logs\gamemodeturbo-YYYY-MM-DD.log`: registro detallado con marca de tiempo de cada simulación, activación y restauración.
- `logs\crash-YYYYMMDD-HHmmss.log`: únicamente si ocurriera un error inesperado.

## Compilar, probar y volver a publicar

```powershell
# Compilar y ejecutar pruebas unitarias (Release)
dotnet build GameModeTurbo.sln -c Release
dotnet test GameModeTurbo.sln -c Release --no-build

# Publicar ejecutable único en release\
dotnet publish src/GameModeTurbo.UI/GameModeTurbo.UI.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o release
```

### Modos de diagnóstico por línea de comandos

- `release\GameModeTurbo.exe --smoke-test`: abre la ventana, espera al primer renderizado y cierra con código `0`.
- `release\GameModeTurbo.exe --dry-run-check`: ejecuta una simulación completa en modo solo lectura, registra el resultado en `logs\` y cierra con código `0`.
