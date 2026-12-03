# Vagrus Dux

*Dux viae*, guía del camino. Mod de navegación para **Vagrus – The Riven Realms**.

Selecciona un lugar, encargo o zona en el Chart y vuelve al mapa de viaje. Dux calcula una ruta con los costes del juego y resalta los tramos conocidos y alcanzables en la jornada actual. Verde indica movimiento normal, amarillo hasta la mitad de la reserva de marcha redondeada hacia arriba y violeta el resto de la marcha disponible. El amarillo indica presupuesto de movimiento. La fatiga depende del estado de la comitatus y de cómo transcurra la jornada.

La ruta se recalcula al moverte, desviarte, acampar o cambiar el equipo. Si seleccionas el círculo de una misión, Dux busca una entrada conocida dentro de esa zona y elige la que cuesta menos puntos de movimiento. Si todavía no hay una entrada conocida, conserva la ruta anterior.

## Requisitos para jugar

- [Vagrus – The Riven Realms](https://store.steampowered.com/app/909660/Vagrus__The_Riven_Realms/) y [Vagrus Mod Framework 1.38.1](https://www.nexusmods.com/vagrustherivenrealms/mods/4), que instala BepInEx 6 para Unity IL2CPP.
- **Windows.** Usa la instalación con `Vagrus.exe`.
- **Linux y Steam Deck.** Usa el mismo ZIP con la versión Windows del juego bajo Proton. En Steam, fuerza Proton en **Propiedades → Compatibilidad** y configura la opción de lanzamiento que documenta el framework.

  ```text
  WINEDLLOVERRIDES="winhttp=n,b" %command%
  ```

La versión nativa `Vagrus.x86_64` queda fuera de esta distribución porque el framework distribuido requiere la versión Windows. Dux se probó en Windows con Vagrus 1.4.50 y VMF 1.38.1. La ejecución bajo Proton está documentada por VMF y queda pendiente de prueba con Dux. El SDK solo es necesario para compilar.

## Instalación

1. Instala el framework en la raíz del juego y arranca Vagrus una vez hasta el menú para que BepInEx genere sus ensamblados de interoperabilidad.
2. Cierra el juego. Si participaste en las pruebas, mueve la carpeta antigua `BepInEx/plugins/VagrusRouteNavigator.Diagnostics` fuera de `BepInEx/plugins`. Ambas distribuciones comparten el identificador de plugin para conservar su configuración.
3. Descarga `vagrus-dux-<versión>.zip` de [Releases](https://github.com/buronix/vagrus-dux/releases) y extráelo directamente en la carpeta donde está `Vagrus.exe`.

El ZIP coloca la DLL en `BepInEx/plugins/VagrusDux/`. El framework busca en `Mods/` los scripts Lua y BepInEx busca en `BepInEx/plugins/` los plugins C# como Dux.

Si prefieres extraer el ZIP en una carpeta temporal, puedes instalarlo desde allí con uno de los scripts incluidos. Cierra el juego antes.

```powershell
.\Install-Dux.ps1 -GamePath 'C:\Steam\steamapps\common\Vagrus - The Riven Realms'
```

```bash
bash install-dux.sh "$HOME/.local/share/Steam/steamapps/common/Vagrus - The Riven Realms"
```

Para desinstalarlo, retira `BepInEx/plugins/VagrusDux`. Los ajustes y el registro de carga se encuentran bajo `BepInEx/config/` y `BepInEx/LogOutput.log`. Busca `Vagrus Route Navigator Diagnostics` en la primera versión.

## Compilación y empaquetado

Instala el [SDK .NET 6.0.428 para Windows o Linux](https://dotnet.microsoft.com/es-es/download/dotnet/6.0). La versión fijada en `global.json` coincide con el perfil `net6.0` que usa esta distribución de BepInEx. Necesitas acceso a una instalación de Vagrus con VMF y `BepInEx/interop` ya generado. En Linux sirve la instalación de Steam bajo Proton o una copia local de sus referencias.

El proyecto SDK está en `src/Dux/Dux.csproj`. Los dos scripts invocan el mismo target `PackageMod` de MSBuild. El ZIP se genera en `dist/` y el empaquetado contiene la DLL propia, los instaladores y la documentación.

```powershell
.\scripts\Build.ps1 -GamePath 'C:\Steam\steamapps\common\Vagrus - The Riven Realms'
```

```bash
bash scripts/build.sh "$HOME/.local/share/Steam/steamapps/common/Vagrus - The Riven Realms"
```

Para preparar una versión nueva, actualiza `Version` en el proyecto, la versión del atributo `BepInPlugin`, el mensaje de arranque y el changelog. Compila desde el commit que vas a publicar. Con [GitHub CLI](https://cli.github.com/) autenticado, puedes publicar ese ZIP desde el checkout. Usa `--prerelease` mientras la versión siga en pruebas.

```bash
gh release create v0.5.0 dist/vagrus-dux-0.5.0.zip --target "$(git rev-parse HEAD)" \
  --title "Vagrus Dux 0.5.0" --notes-file CHANGELOG.md --prerelease
```

## Código y procedencia

- `RouteSearch.cs` calcula rutas de coste mínimo y el presupuesto de movimiento.
- `RouteNavigator.cs` mantiene el destino y dibuja el trazado sobre el mapa.
- `ChartMarkerTargets.cs` interpreta los marcadores visibles y las zonas de búsqueda.
- `RouteDiagnostics.cs` conecta el plugin con BepInEx. `CampDiagnostics.cs` y `GraphExport.cs` proporcionan trazas y un volcado opcional del grafo.

GPL-3.0 según la licencia del repositorio. La navegación usa los nodos y costes expuestos por el juego durante la partida. El [mapa comunitario](https://github.com/thept01/vagrus-interactive-map) se utilizó como referencia para contrastar resultados. El ZIP de Dux incluye únicamente archivos del proyecto.

Referencias técnicas [guía de plugins BepInEx](https://docs.bepinex.dev/master/articles/dev_guide/plugin_tutorial/2_plugin_start.html), [proyectos SDK de .NET](https://learn.microsoft.com/dotnet/core/project-sdk/overview) y [empaquetado ZIP de MSBuild](https://learn.microsoft.com/visualstudio/msbuild/zipdirectory-task).
