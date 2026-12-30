# Cliker Idle Inferno

Juego para PC hecho en Unity: un **roguelite de gestión económica** con base de idle/clicker, ambientado en el infierno. Produces Agonía, pagas mantenimiento y un Tributo que sube en cada ciclo, te endeudas, te expandes por los Círculos y, si administras mal, quiebras. Pensado para publicarse en Steam como pago único.

Estado: prototipo jugable de la fase 1 (núcleo económico). El diseño completo y el plan por fases están en [Docs/DISENO_MAESTRO.md](Docs/DISENO_MAESTRO.md).

## Qué hace falta instalar

| Programa | Versión | Para qué |
|---|---|---|
| Unity (desde Unity Hub) | **6000.0.58f1**, exactamente esa | Abrir y jugar el proyecto |
| Git | cualquiera reciente | Descargar y sincronizar |
| Python | 3.10 o posterior | Las herramientas de `Tools/` (opcional) |
| SDK de .NET | 8 o posterior | Solo para `Tools/verificar_compilacion.py` (opcional) |

Las herramientas de `Tools/` están hechas para Windows. Unity y el juego no dependen de ellas.

Los paquetes de Unity (URP, Input System, TextMesh Pro, Test Framework) se descargan solos al abrir el proyecto: están declarados en `Packages/manifest.json`.

## Descargarlo y abrirlo en un PC nuevo

```powershell
git clone https://Firesnoww@github.com/Firesnoww/Cliker-Idle-Inferno.git
```

1. En Unity Hub: **Add > Add project from disk** y elige la carpeta `Cliker-Idle-Inferno`.
2. Si Unity Hub avisa de que falta la versión del editor, instala la 6000.0.58f1 desde ese mismo aviso.
3. La primera vez Unity tarda unos minutos: reconstruye la carpeta `Library`, que no se guarda en git.
4. Abre la escena `Assets/Cliker/Escenas/Juego.unity` y pulsa Play.

Para comprobar que todo quedó bien sin abrir el editor (con el proyecto cerrado en Unity):

```powershell
python Tools/unity_lote.py pruebas-edit
```

Debe terminar con `fallidas=0`.

## Sincronizar entre dos PC

Al empezar a trabajar:

```powershell
git pull
```

Al terminar:

```powershell
git add -A
```

```powershell
git commit -m "Lo que cambiaste"
```

```powershell
git push
```

Cierra Unity (o al menos guarda la escena) antes de hacer `git pull` o `git commit`, para que no queden cambios a medias.

## Qué hay en cada carpeta

| Carpeta | Contenido |
|---|---|
| `Assets/Cliker` | Todo el código y los datos propios del juego |
| `Assets/Cliker/Escenas/Juego.unity` | La escena del juego |
| `Assets/Cliker/Datos` | Catálogos y configuración (ScriptableObjects). Aquí se cambia el balance sin tocar código |
| `Assets/Cliker/Tests` | Pruebas de lógica (EditMode) y de partida completa (PlayMode) |
| `Docs` | Documento maestro de diseño y guía del juego |
| `Tools` | Herramientas de línea de comandos |
| `Packages`, `ProjectSettings` | Configuración del proyecto de Unity |

En Unity, el menú **Cliker** genera la escena, los prefabs base y los catálogos. *Construir TODO* solo crea lo que falte; *Avanzado > Regenerar TODO* vuelve a generar y pisa lo generado.

## Herramientas (`Tools/`)

| Orden | Qué hace | Requisito |
|---|---|---|
| `python Tools/verificar_compilacion.py` | Compila todo el C# de `Assets/Cliker` en segundos | Haber abierto el proyecto en Unity una vez; SDK de .NET |
| `python Tools/unity_lote.py pruebas-edit` | Pruebas de lógica | Proyecto **cerrado** en Unity |
| `python Tools/unity_lote.py pruebas-play` | Pruebas de partida completa; deja capturas en `Logs/Capturas` | Proyecto **cerrado** en Unity |
| `python Tools/unity_lote.py construir` | Menú *Construir TODO* sin abrir el editor | Proyecto **cerrado** en Unity |
| `python Tools/puente.py estado` | Maneja el Unity que ya está abierto (`activar` la primera vez) | Proyecto **abierto** en Unity |
| `python Tools/simular_partida.py` | Simula una partida para comparar valores de balance | Solo Python |

`unity_lote.py` necesita que Unity tenga una licencia activa en ese PC: abre Unity Hub e inicia sesión antes de usarlo. Si avisa de que no hay licencia, es eso.

Si Unity no está instalado en la carpeta habitual de Unity Hub, indica dónde está con la variable de entorno `UNITY_EXE` (ruta completa a `Unity.exe`).

## Documentación

- [Docs/DISENO_MAESTRO.md](Docs/DISENO_MAESTRO.md): diseño, decisiones aprobadas, plan por fases y estado de implementación.
- [Docs/GUIA_DEL_JUEGO.md](Docs/GUIA_DEL_JUEGO.md): qué sistemas hay, dónde está cada cosa y cómo cambiarla sin código.
- [CLAUDE.md](CLAUDE.md): contexto para continuar el desarrollo con Claude.

## Lo que no está en git

- `Library`, `Temp`, `Logs`, `obj`, `UserSettings` y los `.csproj`/`.sln`: Unity los vuelve a crear.
- La partida guardada: está en la carpeta de datos del usuario de cada PC, no en el proyecto.
- La versión anterior del juego (idle clásico) sí está: es la etiqueta `idle-clasico`.
