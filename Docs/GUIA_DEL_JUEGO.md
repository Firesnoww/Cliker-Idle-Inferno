# Guía del juego (estado tras las fases 0–6, sin Steam)

**Fecha:** 2026-11-17

Resumen de qué hay, dónde está cada cosa y cómo cambiarla sin tocar código.

> **Cambio de dirección (2026-12-25).** El juego pasa de idle clásico a roguelite de gestión. El diseño completo y el plan están en `Docs/DISENO_MAESTRO.md`. Lo que sigue en esta guía describe la base técnica, que se mantiene; las partes sobre gacha, prestigio y progreso con el juego cerrado corresponden al idle clásico, guardado en la etiqueta de git `idle-clasico`.

## 0. El prototipo del roguelite (fase 1)

**Cómo se juega ahora:**

1. Haces clic y compras edificios, como antes. Cada edificio cuesta mantenimiento.
2. El tiempo se divide en ciclos. Al cerrar cada uno se paga el **Tributo**, que sube ciclo a ciclo.
3. En la pestaña **Finanzas** ves reservas, ingresos, gastos, neto, Tributo próximo y si te alcanzará para pagarlo. Ahí también suspendes o vendes edificios, pides crédito y pagas deuda.
4. Cuando tienes edificios y Agonía suficientes, te **expandes** al siguiente Círculo: abre edificios nuevos y la tasa del Tributo vuelve a empezar.
5. Si la deuda supera tu límite de crédito, recibes un **aviso de quiebra** con la partida en pausa. Si en el siguiente cierre sigue así, es **bancarrota**.
6. Al terminar (bancarrota, abdicación o conquista del último Círculo) recibes **Legado** y empiezas una administración nueva.

La Oficina muestra siempre el Círculo, el ciclo, el tiempo hasta el cierre, el Tributo próximo y el neto. El botón **Pausa** detiene el tiempo. Con el juego cerrado la partida no avanza.

**Dónde cambiar las reglas de la partida (sin código):** `Assets/Cliker/Datos/ConfiguracionPartida.asset`. Ahí están la duración del ciclo, el ritmo de producción, el mantenimiento, el crédito, los Círculos y el Legado. Todos los valores son provisionales.

**Para probar números antes de llevarlos a Unity:**

```
python Tools/simular_partida.py ritmo=3 acel=1.9 ciclo=120 crecimiento=1.12 bot=eficiente
```

Los otros jugadores automáticos son `bot=pasivo` y `bot=sin_expandir`; ambos deben acabar en bancarrota.

**Piezas nuevas de interfaz:** la zona `Zona_Finanzas` de la escena y el prefab `Fila_Activo` (cada edificio en la lista de finanzas). Como el resto, usan formas planas para que las sustituyas por tu arte.

## 1. Cómo abrir y jugar

- Escena del juego: `Assets/Cliker/Escenas/Juego.unity` (es la primera de la build).
- `Assets/Cliker/Base_Cliker.unity` es tu prototipo original. No se ha tocado y ya no entra en la build.
- Menú **Cliker** en Unity:
  - **Construir TODO (crea solo lo que falte)**: genera catálogos, prefabs base y la escena. Nunca pisa nada que ya exista.
  - **Avanzado > Regenerar TODO desde cero**: vuelve a generar la escena, los prefabs base y los catálogos. **Pierdes lo que hayas cambiado a mano en ellos.** No toca `Fila_Edificio`, `Tarjeta_Mejora_Produccion`, `Icono_MejoraObtenida` ni `Base_Cliker.unity`.

## 2. Qué sistemas hay

| Sistema | Qué hace | Script principal |
|---|---|---|
| Economía | Agonía, producción, compras x1/x10/x100/Máx | `Gestor_Economia` |
| Bonificaciones | Combina TODOS los multiplicadores en un solo sitio | `SistemaModificadores` |
| Edificios e Infraestructura | Lo que ya tenías, ahora con bonificaciones | `Productor`, `Infraestructura` |
| Mejoras generales | Clic, producción global, descuentos, almas errantes | `Gestor_Mejoras` |
| Prestigio | "Renacer": reinicia la vida a cambio de almas permanentes | `Gestor_Prestigio` |
| Gacha | Aspectos de los 7 pecados, con niveles y ranuras de equipo | `Gestor_Gacha` |
| Almas errantes | El equivalente a la galleta dorada | `Gestor_Eventos` |
| Logros | 44 logros; cada uno da +1 % de producción y 1 óbolo | `Gestor_Logros` |
| Estadísticas | Contadores históricos | `Gestor_Estadisticas` |
| Juego cerrado | Producción mientras no juegas (50 %, hasta 4 h, mejorable) | `Gestor_Offline` |
| Opciones | Volumen, idioma, notación, pantalla completa | `Gestor_Opciones` |
| Audio | Sonidos con tono provisional hasta que pongas los clips | `Gestor_Audio` |
| Avisos y sonido | Único sitio que conecta el juego con audio y avisos | `Gestor_Feedback` |
| Guardado | JSON versión 4, con migración desde las anteriores | `Gestor_Guardado` |

Qué se pierde y qué se conserva al **renacer**:

- Se pierde: Agonía, edificios, Infraestructura, mejoras generales y efectos temporales.
- Se conserva: almas, mejoras permanentes, aspectos y óbolos, logros y estadísticas.

## 3. Dónde cambiar cada cosa (sin código)

| Quiero cambiar... | Dónde |
|---|---|
| Cualquier texto o nombre, en español o inglés | `Assets/Cliker/Resources/Localizacion/textos.txt` |
| Costo, producción o icono de un edificio | `Assets/Cliker/Scripts/Scriptable/Edificio NN.asset` |
| Mejoras generales (costo, condición, efecto) | `Assets/Cliker/Datos/CatalogoMejoras.asset` |
| Logros y lo que da cada uno | `Assets/Cliker/Datos/CatalogoLogros.asset` |
| Aspectos, probabilidades, garantías y ranuras del gacha | `Assets/Cliker/Datos/CatalogoGacha.asset` |
| Fórmula de almas y mejoras permanentes | `Assets/Cliker/Datos/ConfiguracionPrestigio.asset` |
| Frecuencia y recompensas de las almas errantes | Objeto `Sistemas/GestorEventos` de la escena |
| Horas y eficiencia con el juego cerrado | Objeto `Sistemas/GestorOffline` de la escena |
| Sonidos y música | Objeto `Sistemas/GestorAudio` (arrastra tus clips a cada hueco) |

Los nombres de edificios, mejoras, logros y aspectos son **provisionales**: están todos en `textos.txt`.

Las descripciones de mejoras, logros y aspectos **no se escriben**: se generan solas a partir de sus números. Si cambias un efecto en el asset, cambia su texto.

Si añades un elemento nuevo a un catálogo, dale un `id` que no exista y añade su nombre en `textos.txt` con la clave `mejora.<id>`, `logro.<id>`, `aspecto.<id>` o `prestigio.<id>`. Hay una prueba que avisa si falta alguno.

## 4. Cómo poner tu arte

Todo lo generado usa formas y colores planos. Cada pieza es un objeto o un prefab con nombre claro, y los scripts solo dependen de las referencias de su Inspector: puedes mover, recolocar y sustituir lo que quieras mientras esas referencias sigan asignadas.

Prefabs (`Assets/Cliker/Prefabs/Ui`). Editar el prefab cambia todas sus apariciones:

| Prefab | Dónde se usa |
|---|---|
| `Fila_Edificio` (tuyo) | Lista de edificios |
| `Tarjeta_Mejora_Produccion` (tuyo) | Mejoras de cada edificio |
| `Icono_MejoraObtenida` (tuyo) | Rejilla de mejoras obtenidas |
| `Fila_Infraestructura` | Lista de Infraestructura |
| `Tarjeta_Generica` | Mejoras generales, mejoras de prestigio, aspectos y logros |
| `Evento_AlmaErrante` | El alma que aparece de vez en cuando |
| `Texto_Flotante` | El "+12" de cada clic |
| `Aviso` | Avisos de la esquina inferior derecha |

En tu `Fila_Edificio` solo se hizo un cambio: se conectó el campo nuevo `imagenIcono` a su hijo `Image`, para que muestre el icono que pongas en cada `DatosEdificio`.

Escena (`Juego.unity`), dentro de `Canvas`:

- `Columna_Izquierda/Panel_Click`: Agonía, producción, botón grande (`Boton_Click`) y efectos activos.
- `Columna_Izquierda/Panel_Oficina`: almas, óbolos y accesos a Renacer, Logros, Estadísticas y Opciones.
- `Columna_Derecha/Botonera`: pestañas y selector x1/x10/x100/Máx.
- `Columna_Derecha/Zonas`: una zona por pestaña.
- `Capa_Eventos`: zona donde pueden aparecer las almas errantes.
- `Capa_Avisos` y `Popups`: avisos y ventana emergente.

Los colores por rareza del gacha y los de logro conseguido/pendiente están en el Inspector de `Zona_Gacha` y `Zona_Logros`.

## 5. Balance

La producción base de los 21 edificios se rebalanceó: antes el costo subía ×8–×18 por edificio y la producción solo ×4, así que los edificios 17–21 eran inalcanzables. Ahora la amortización crece ×2,6 por edificio.

| Edificio | Producción antes | Producción ahora |
|---|---|---|
| 1 | 1 | 1 |
| 2 | 5 | 3.1 |
| 3 | 20 | 9.6 |
| 4 | 80 | 31 |
| 5 | 300 | 110 |
| 6 | 1 200 | 350 |
| 7 | 5 000 | 1 300 |
| 8 | 20 000 | 5 200 |
| 9 | 80 000 | 24 000 |
| 10 | 320 000 | 120 000 |
| 11 | 1.3e6 | 640 000 |
| 12 | 5.2e6 | 3.7e6 |
| 13 | 2.1e7 | 2.2e7 |
| 14 | 8.5e7 | 1.4e8 |
| 15 | 3.4e8 | 9e8 |
| 16 | 1.4e9 | 6e9 |
| 17 | 5.6e9 | 4.1e10 |
| 18 | 2.2e10 | 2.9e11 |
| 19 | 9e10 | 2.1e12 |
| 20 | 3.6e11 | 1.6e13 |
| 21 | 1.5e12 | 1.2e14 |

Los costos no se tocaron. Fórmula de almas: `(Agonía de todas las vidas / 1e8) ^ 0.3`, con +2 % de producción por alma.

Con estos números, el simulador estima que un jugador eficiente llega al edificio 10 en unas 3 horas, al 13 en unas 18 horas y al 21 en unas 65 horas de juego, repartidas en unos 15 renacimientos. Es una **estimación de simulador**, no una medición jugando: hay que ajustarla probando.

Para probar otros números antes de llevarlos a Unity:

```
python Tools/simular_balance.py [factor] [divisor_almas] [exponente] [bono_por_alma]
```

## 6. Herramientas de desarrollo (`Tools/`)

| Herramienta | Para qué | Requisito |
|---|---|---|
| `verificar_compilacion.py` | Comprobar en segundos que el C# compila | Ninguno |
| `puente.py` | Manejar el Unity abierto: recompilar, construir, pruebas | Proyecto **abierto** en Unity |
| `unity_lote.py` | Lo mismo en modo lote | Proyecto **cerrado** en Unity |
| `simular_balance.py` | Estimar cuánto tarda la progresión | Ninguno |

Pruebas automáticas: 86 de lógica (EditMode) y 6 que juegan una partida en la escena real (PlayMode). Las PlayMode usan una carpeta de guardado temporal, así que nunca tocan tu partida, y dejan capturas de cada pestaña en `Logs/Capturas`.

## 7. Lo que falta

- **Steam**: Steamworks, logros de Steam, guardado en la nube, página de tienda y build final. Pendiente de decidir contigo.
- **Arte, sonido y música definitivos.**
- **Gacha**: es una versión base hecha sin tu explicación. Todo su diseño está en `CatalogoGacha.asset`, pero si tu idea es otra, se rehace.
- **Balance**: solo está validado con el simulador.
- **Nombre de empresa y de producto** (`DefaultCompany` / `Cliker_Inferno`): definen la carpeta del guardado, así que conviene fijarlos antes de que nadie más tenga partidas.
