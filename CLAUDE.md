# Contexto para Claude

Este archivo resume lo necesario para continuar el proyecto en cualquier PC. El detalle está en `Docs/DISENO_MAESTRO.md` (diseño, decisiones y plan) y `Docs/GUIA_DEL_JUEGO.md` (dónde está cada cosa). Léelos antes de cambiar el diseño o el balance.

Responde siempre en español. El autor escribe de forma informal y con erratas; interpreta la intención.

## Qué es

Juego de Unity para PC, pensado para Steam como pago único. Empezó como idle clásico (tipo Cookie Clicker con gacha) y el 2026-12-24 cambió a **roguelite de gestión económica**: el idle es el motor de producción y la partida se gana o se pierde administrando. Moneda: Agonía.

- Unity **6000.0.58f1**, URP, uGUI + TextMesh Pro, Input System.
- Código propio solo en `Assets/Cliker`. Rama de trabajo: `main`.
- El idle clásico completo quedó en la etiqueta de git `idle-clasico`.

## Estado actual (2026-12-30)

- **Fase 0 hecha:** decisiones D1 a D14 aprobadas por el autor.
- **Fase 1 hecha y probada con pruebas automáticas, pendiente de que el autor la juegue:** partida por ciclos con pausa, mantenimiento por edificio, suspender y vender, Tributo, deuda y crédito, aviso de quiebra y bancarrota, cuatro Círculos con expansión y conquista, Legado al terminar, pestaña Finanzas, pantalla de fin de partida, partida congelada con el juego cerrado, guardado v5.
- Desactivado durante el prototipo (código intacto, sin pestañas): gacha, prestigio voluntario y bono permanente de los logros.
- Pruebas: 108 de lógica (EditMode) y 6 de partida completa (PlayMode), todas en verde.
- El balance sale del simulador, no de jugar. Todos los números son provisionales y están en `Assets/Cliker/Datos/ConfiguracionPartida.asset`.

## Lo siguiente

1. El autor juega la fase 1 y responde tres preguntas: ¿hay decisiones interesantes o siempre conviene lo mismo?, ¿se entiende por qué se quiebra?, ¿el ritmo se siente bien? El simulador indica que el margen entre ganar y quebrar es estrecho: es lo primero que hay que mirar.
2. Con esa validación, **fase 2**: manifestaciones de pecados (elegir 1 de 3 cartas al empezar; deben cambiar reglas, no solo porcentajes), oportunidades con elección y gastar el Legado con los primeros retos de desbloqueo.
3. Después: fase 3 objetos y gacha de partida, fase 4 personajes y Pactos, fase 5 instituciones, fase 6 contenido y pulido, fase 7 Steam.

No empieces la fase 2 hasta que el autor haya validado la fase 1.

## Decisiones del autor

Están razonadas en la sección 10 de `Docs/DISENO_MAESTRO.md`. Resumen:

| | Decisión |
|---|---|
| D1 | La presión es un Tributo creciente, organizado por Círculos |
| D2 | Se puede abdicar; el prestigio se calcula por hitos |
| D3 | Conquistar el último Círculo es la victoria; modo sin fin opcional |
| D4 | Los objetos son de la partida; la herencia entre partidas es mínima |
| D5 | El gacha se paga con Agonía; las Almas son para instituciones, forja y contratación; los óbolos se retiran |
| D6 | El gacha rota por ciclos de partida, no por reloj real |
| D7 | Cada tirada ofrece 3 opciones y se elige 1 |
| D8 | Con el juego cerrado solo avanzan proyectos del legado; la partida queda congelada |
| D9 | El prestigio da Legado de opciones, no multiplicadores |
| D10 | Ranuras progresivas (hasta 5 runas + 1 aspecto por edificio) |
| D11 | Distritos abstractos en vez de mapa |
| D12 | El prototipo son las fases 1 y 2, sin gacha nuevo ni personajes |
| D13 | Narrativa de dinastía |
| D14 | Una partida dura una o dos horas (ciclos de 120 s, ritmo de producción ×3) |

Principios del encargo: sin microtransacciones ni mecánicas de retención; la bancarrota es una derrota real pero el jugador debe poder anticiparla y reaccionar; todos los sistemas conectados entre sí.

## Reglas de trabajo

- **Steam va al final del todo y hay que preguntar al autor antes de empezar esa parte.**
- **El arte lo pone el autor.** Claude solo deja interfaz base (formas planas, prefabs con nombre claro) como referencia.
- **El generador no pisa lo hecho a mano.** *Cliker > Construir TODO* solo crea lo que falta. *Regenerar TODO* pisa la escena, los prefabs base y los catálogos generados: no lo lances sin avisar si el autor ha podido tocarlos.
- **Fase a fase.** Cada fase se valida jugando antes de empezar la siguiente.
- No fijar valores económicos, probabilidades, tiempos ni multiplicadores como definitivos sin justificar su función. Van en ScriptableObjects, no en el código.
- No eliminar ni reconstruir sin necesidad lo que ya funciona. No implementar mecánicas en masa sin presentar antes el diagnóstico y la propuesta.
- **Git:** `git pull` al empezar. Commit y push solo cuando el autor lo pida; siempre a `main`, nunca con `--force`, y nunca descartar cambios suyos.
- Cuidar el consumo: sin flujos multiagente salvo que el autor los pida.
- El autor suele tener Unity abierto (a veces varios proyectos) y estar usando el equipo: no cerrar Unity, no mandar clics ni quitarle el foco.
- Informar con claridad de lo que se comprobó y lo que no (por ejemplo, "probado con pruebas automáticas, no jugado a mano").

## Arquitectura

- Ensamblados: `Cliker.Guardado` (datos y disco, sin Unity), `Cliker.Runtime` (`Assets/Cliker/Scripts`), `Cliker.Editor`, `Cliker.Puente.Editor`, `Cliker.Guardado.Tests` (EditMode), `Cliker.Pruebas.PlayMode`.
- `Scripts/Partida/`: `MotorPartida` (reglas de la partida en C# puro, sin Unity), `LibroMayor` (ingresos y gastos por categoría) y `Gestor_Partida` (MonoBehaviour fino que conecta el motor con la economía).
- `Scripts/Data/ConfiguracionPartida.cs` y su asset: todos los números de la partida.
- `Scripts/Base/Gestor_Economia.cs` y `Productor.cs`: producción, compras, mantenimiento, suspensión y venta.
- `SistemaModificadores`: único sitio donde se suman bonificaciones (`IFuenteModificadores`).
- Guardado en JSON con migraciones (`MigradorGuardado`, versión 5). Cada sistema guardable implementa `IGuardable` y se registra en `Gestor_Guardado`.
- Textos en `Assets/Cliker/Resources/Localizacion/textos.txt`, formato `clave|español|english`, mediante `Loc`.
- La escena `Assets/Cliker/Escenas/Juego.unity`, los prefabs base y los catálogos los genera `Assets/Cliker/Editor/ConstructorCliker*.cs`. Para cambiar la interfaz generada se edita el constructor y se regenera.
- `Assets/Cliker/Base_Cliker.unity` es el prototipo original del autor: no tocar.

## Comandos útiles

Comprobar antes de elegir herramienta si el proyecto está abierto en Unity: existe `Temp/UnityLockfile`.

| Orden | Cuándo |
|---|---|
| `python Tools/verificar_compilacion.py` | Tras cada cambio de C#. Segundos, sin Unity |
| `python Tools/unity_lote.py pruebas-edit` | Proyecto cerrado. Pruebas de lógica |
| `python Tools/unity_lote.py pruebas-play` | Proyecto cerrado. Partida completa; capturas en `Logs/Capturas` |
| `python Tools/unity_lote.py construir` / `regenerar` | Proyecto cerrado. Menú Cliker sin abrir el editor |
| `python Tools/puente.py activar` y luego `refrescar`, `pruebas-edit`, `pruebas-play`, `estado` | Proyecto abierto en Unity |
| `python Tools/simular_partida.py [clave=valor ...]` | Probar balance. Bots: `eficiente`, `pasivo`, `sin_expandir`; jugador lento con `reaccion=4 compras=1` |

Los resultados de las pruebas quedan en `Logs/resultados_pruebas-*.xml`.

## Trampas conocidas

- En un PC nuevo, `verificar_compilacion.py` necesita que Unity haya importado el proyecto una vez (usa `Library/ScriptAssemblies`).
- Las pruebas pueden dejar modificado `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`. Es un efecto secundario: restaurarlo con `git checkout --` antes de hacer commit.
- `unity_lote.py` termina con código 198 si Unity no tiene licencia activa en ese PC (Unity Hub sin sesión iniciada). No es un fallo del proyecto: lo arregla el autor iniciando sesión en Unity Hub.
- Tras abrir el proyecto, `ProjectSettings/EditorBuildSettings.asset` puede salir como modificado sin que `git diff` muestre nada: son solo finales de línea.
- Las pruebas PlayMode guardan en una carpeta temporal (`Gestor_Guardado.CarpetaDePruebas`): no tocan la partida real.
- Una escena con un ScrollRect que oculta su barra queda marcada como modificada sola; por eso las listas generadas usan barra permanente.
- Los parches de varias líneas con heredocs en Bash rompen comillas y `\n` en Windows: mejor escribir un `.py` y ejecutarlo.
- `Tributo próximo` usa el máximo entre el pico de producción y la producción actual; suspender edificios no lo reduce.
- Nombre de empresa y producto siguen en `DefaultCompany` / `Cliker_Inferno` y definen la carpeta del guardado: cambiarlos mueve la partida guardada.
