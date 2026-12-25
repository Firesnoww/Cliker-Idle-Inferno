# Clicker Inferno — Documento maestro de diseño

**Versión:** 0.2
**Fecha:** 2026-12-25
**Estado:** decisiones D1 a D14 aprobadas el 2026-12-25 (D14: una partida dura una o dos horas). Fase 1 implementada; ver la sección 12.
**Base:** tu texto "Reestructuración del diseño y desarrollo" y el código actual (commit `9e640d6`).

Este documento es la referencia para el desarrollo posterior. No fija números definitivos: los que usa el prototipo son provisionales, están todos en un asset de configuración y se explican en la sección 12.

Cómo leerlo:

- **[BRIEF]** es algo que pediste tú.
- **[PROPUESTA]** es algo que añado o cambio yo, con su motivo.
- **[D n]** es una decisión que necesita tu aprobación; están todas reunidas en la sección 10.

---

## 1. Identidad

**Qué es:** un roguelite de gestión económica. El jugador es un demonio que levanta un imperio infernal, lo sostiene mientras puede y, cuando quiebra, deja un legado al siguiente gobernante.

**Referentes [BRIEF]:** Cookie Clicker (producción exponencial y mecánicas secundarias), The Binding of Isaac (variedad, combinaciones, desbloqueos), Game Dev Tycoon (gastos, expansión, bancarrota).

**Modelo de negocio [BRIEF]:** pago único. Sin microtransacciones ni mecanismos de retención.

**Pilares de diseño.** Sirven para decidir qué entra y qué no:

1. **Sostener, no solo crecer.** Toda expansión trae una obligación.
2. **Cada partida es distinta.** La variedad nace de las manifestaciones, los objetos y las oportunidades, no de números más grandes.
3. **El riesgo lo elige el jugador.** Nada lo arruina sin haberle avisado antes.
4. **Todo está conectado.** Un sistema que no produce ni consume nada de otro sistema no entra.
5. **Lo permanente abre opciones; no regala poder.**

---

## 2. Diagnóstico del proyecto actual

### 2.1 Qué hay

Un idle clásico completo y probado (86 pruebas de lógica y 6 de partida completa en verde): clic, 21 edificios, Infraestructura, mejoras, prestigio voluntario, gacha de colección permanente, almas errantes, logros, estadísticas, progreso con el juego cerrado, opciones, guardado y dos idiomas.

Lo importante para la reestructuración es cómo está hecho:

- **Las bonificaciones pasan por un único punto** (`SistemaModificadores`): cada sistema declara sus modificadores y nadie multiplica por su cuenta.
- **El contenido es datos**, no código: catálogos de mejoras, logros, gacha y prestigio.
- **Condiciones y métricas genéricas** (`Condicion`, `MetricaJuego`): "tener N edificios", "haber hecho N clics".
- **Guardado por secciones con migraciones** (formato versión 4).
- **Interfaz generada** por una herramienta de editor que no pisa lo hecho a mano.
- **Herramientas de verificación:** compilación rápida, pruebas en lote, simulador de balance.

### 2.2 Qué se reutiliza, qué se modifica y qué es nuevo

| Pieza actual | Destino | Qué pasa con ella |
|---|---|---|
| `SistemaModificadores` | Se reutiliza y se amplía | Más estadísticas (mantenimiento, salarios, energía, precio del gacha, duración de contratos) y ámbitos nuevos (por etiqueta, personaje, contrato) |
| `Condicion` / `MetricaJuego` / `ContextoJuego` | Se reutiliza y se amplía | Es la base de los desafíos de desbloqueo; faltan métricas de partida y condiciones "sin usar X" |
| Datos de edificios, `Productor` | Se modifica | Gana estado (activo o suspendido), mantenimiento, venta y ranuras de runas y aspecto |
| `Gestor_Economia` (1170 líneas) | Se modifica por partes | Hoy solo suma producción y cobra compras. Se le extrae un libro mayor de ingresos y gastos; no se reescribe |
| Infraestructura | Se transforma | Encaja como base de la expansión por Círculos (sección 4.4) |
| Mejoras generales (`Gestor_Mejoras`) | Se transforma | Pasa a ser la institución de Investigación |
| Almas errantes (`Gestor_Eventos`) | Se reutiliza y se amplía | Se conservan; se añaden oportunidades con elección |
| Logros (`Gestor_Logros`) | Se transforma | Pasan a ser desafíos que desbloquean contenido en vez de dar +1 % |
| Prestigio (`Gestor_Prestigio`) | Cambio estructural | Deja de ser un botón voluntario con +2 % por alma; se calcula al terminar la partida y se gasta en opciones |
| Gacha (`Gestor_Gacha`) | Cambio estructural | Hoy es una colección permanente con copias y niveles. Pasa a inventario de partida, con tipos de objeto y rotaciones |
| Aspectos de pecado del gacha actual | Se reaprovechan | Son el germen de las manifestaciones (sección 4.5) |
| Progreso con el juego cerrado (`Gestor_Offline`) | Cambio estructural | La partida se congela; el sistema se reorienta a procesos del legado |
| Guardado | Se modifica | Versión 5: separa perfil permanente, partida en curso y procesos fuera de línea |
| Localización, formateo de números, audio, opciones, estadísticas, avisos | Se reutilizan | Sin cambios de fondo |
| Generador de interfaz, pruebas, simulador | Se reutilizan y se amplían | Paneles nuevos; el simulador pasa a jugar partidas con bancarrota |

**Sistemas nuevos:** ciclo de vida de la partida y reloj de partida, libro mayor y deuda, Tributo y Círculos, manifestaciones, inventario de objetos, runas y aspectos de edificio, personajes y equipamiento, puestos, Pactos, forja, instituciones, perfil de legado y desbloqueos.

### 2.3 Riesgo técnico principal

`Gestor_Economia` concentra demasiado. Si cada sistema nuevo se enchufa directamente a él, se vuelve inmanejable. La sección 8 propone separar la lógica de la partida en clases sin dependencia de Unity, que se puedan probar y simular a gran velocidad.

---

## 3. Evaluación crítica de la propuesta

La dirección es buena y tiene identidad. Estos son los problemas que encontré, ordenados por gravedad.

### P1. Sin una presión que crezca, la bancarrota no llega nunca

En un idle los ingresos crecen de forma exponencial. Si el mantenimiento es una fracción de lo que produce cada edificio, el neto siempre es positivo: los gastos reducen el ritmo pero no amenazan a nadie. Y si el mantenimiento supera a la producción, simplemente no se compra ese edificio. En ambos casos, un jugador prudente llega a un punto estable y la partida no termina.

**[PROPUESTA]** Añadir una exigencia externa que crezca con el imperio: el **Tributo** (sección 4.4). Es lo que convierte "crecer" en "crecer lo bastante rápido y sin romperse". **[D1]**

### P2. Si la partida solo acaba por bancarrota, hay dos efectos indeseados

- Una partida estable pero estancada obliga a arruinarse a propósito para pasar a la siguiente.
- Si el prestigio se calcula al quebrar, lo óptimo puede ser crecer de forma temeraria y estrellarse.

**[PROPUESTA]** Permitir **abdicar** (cerrar la partida voluntariamente) y calcular el prestigio por los **hitos alcanzados**, no por el estado final. Así quebrar tarde nunca vale menos que quebrar pronto. **[D2]**

### P3. Idle con el juego abierto y bancarrota real chocan

Tu decisión de congelar la partida al cerrar el juego (punto 14) es correcta. Queda otro caso: el juego abierto en segundo plano mientras el jugador no mira.

**[PROPUESTA]** Tres salvaguardas: pausa siempre disponible; alertas de proyección ("al ritmo actual, números rojos en N ciclos"); y **protocolos de emergencia** configurables (por ejemplo, suspender automáticamente los edificios menos rentables). Estos protocolos encajan como especialidad de la Pereza.

### P4. Números exponenciales y gestión legible

Un panel de ingresos y gastos con cifras como 4,1e10 no ayuda a decidir.

**[PROPUESTA]** Dos reglas: todos los costos recurrentes se definen **en relación con el tamaño de lo que gravan** (nunca como constantes), y el panel de finanzas muestra sobre todo **proporciones** ("los salarios son el 18 % de tus ingresos") y tendencias.

### P5. La rotación del gacha en tiempo real es un mecanismo de retención

Contradice el pago único y tu propia condición de no perjudicar a quien no se conecta a cierta hora.

**[PROPUESTA]** Rotación por **tiempo de partida** (ciclos, sección 4.1), con calendario visible por adelantado. Es predecible, planificable y no depende del reloj real. **[D6]**

### P6. Gacha y roguelite: hay que decidir qué sobrevive a la partida

Si todo lo obtenido persiste, cada partida empieza resuelta; tú mismo lo señalas en el punto 12. Pero si nada persiste, la forja necesita que los duplicados aparezcan dentro de una misma partida.

**[PROPUESTA]** Los objetos son **de la partida**. Lo permanente es el **desbloqueo**: qué puede salir. Como mejora del legado, se puede heredar un número muy pequeño de objetos. **[D4]**

### P7. Ocho tipos de recompensa en una sola bolsa diluyen las tiradas

Cuantos más tipos haya, menos probable es que salga lo que la estrategia necesita, y la tirada se siente como perder.

**[PROPUESTA]** Rotaciones por categoría (como planteas) y, además, que cada tirada muestre **tres opciones para elegir una**. Da control sin quitar azar, y lo no elegido puede quedar como material. **[D7]**

### P8. Forja con espera y partida congelada: contradicción

Si la forja avanza con el juego cerrado mientras la partida está congelada, cerrar el juego se convierte en la forma de saltarse la espera sin pagar gastos. Si no avanza, no es un "proceso seguro fuera de línea".

**[PROPUESTA]** Todo lo que pertenece a la partida (forja, contratos, investigación de partida) corre en **tiempo de partida**. Con el juego cerrado solo avanzan los **proyectos del legado**, que no tocan la partida activa. **[D8]**

### P9. Demasiadas ranuras

21 edificios con 5 runas y 1 aspecto son 126 ranuras, más 5 por personaje. Es mucha gestión y exige una cantidad enorme de objetos por partida.

**[PROPUESTA]** Ranuras **progresivas**: cada edificio empieza con pocas y abre más al desarrollarse. Además, herramientas de comodidad (equipar lo mejor, guardar configuraciones). **[D10]**

### P10. "Que no sean solo porcentajes" tiene un costo

Un porcentaje es un dato. Una regla nueva ("los edificios suspendidos no pagan mantenimiento") necesita un punto en el código que la consulte.

**[PROPUESTA]** Un **vocabulario cerrado** de reglas y disparadores (sección 8.3). Cada regla nueva es un cambio pequeño y acotado, y el contenido las combina libremente. Conviene asumir que el número de reglas distintas es el verdadero presupuesto de diseño.

### P11. Demasiadas monedas

Agonía, almas, óbolos, energía, materiales, catalizadores y prestigio serían siete.

**[PROPUESTA]** Cuatro recursos como máximo (sección 4.2). Materiales y catalizadores son objetos, no monedas. Los óbolos actuales se retiran. **[D5]**

### P12. Alcance

Todo lo descrito, con seis instituciones, es un proyecto de años. El riesgo es acabar con muchos sistemas a medias y sin saber si el núcleo es divertido.

**[PROPUESTA]** Construir primero el núcleo (economía con bancarrota, manifestaciones, ciclo entre partidas) y validarlo antes de añadir capas (sección 9). **[D12]**

El caso más caro es el **urbanismo espacial**: colocar edificios en un mapa con adyacencias es, en la práctica, otro juego y obliga a rehacer toda la interfaz. Propongo empezar por **distritos abstractos** y dejar el mapa para más adelante, si el juego lo pide. **[D11]**

### P13. El prestigio actual rompería la dificultad

Hoy cada alma da +2 % de producción permanente y cada logro +1 %. En un roguelite eso hace que las partidas se vuelvan triviales con el tiempo.

**[PROPUESTA]** El legado compra **opciones** (más cartas iniciales, nuevas rotaciones, contenido en la bolsa), con muy poco poder directo y siempre con tope. **[D9]**

### P14. Dificultad "no arbitraria" y azar

Son compatibles si el azar está en lo que se **ofrece** (cartas, tiradas, oportunidades) y no en lo que se **quita**. Regla: ningún evento perjudica sin que el jugador lo haya aceptado o haya podido verlo venir.

### P15. Tono de los clientes de los Pactos

El humor negro con arquetipos funciona. Deben ser personajes inventados, sin parecido reconocible con personas reales ni con personajes de otras obras.

---

## 4. Modelo de juego propuesto

### 4.1 Tiempo de partida

**[PROPUESTA]** La partida tiene su propio reloj, que solo avanza con el juego abierto y sin pausa. Se divide en **ciclos** (periodos fiscales). Todo lo que ocurre dentro de la partida se mide con ese reloj: mantenimiento, contratos, forja, rotación del gacha, Tributo.

Al final de cada ciclo hay un **cierre**: se cobra el Tributo, rota el gacha, se presenta el informe y puede ofrecerse una oportunidad.

Ventajas: nada depende del reloj real, el juego puede pausarse sin trampa y la partida es reproducible para pruebas.

La duración objetivo de una partida condiciona el largo del ciclo y todo el balance. **[D14, aprobada]** Una partida dura **una o dos horas**: cabe en una sentada, y con la pausa y el congelado al cerrar se puede repartir en varias. Eso da entre 25 y 45 cierres por partida con ciclos de dos minutos.

### 4.2 Recursos

| Recurso | Qué es | De dónde sale | En qué se gasta |
|---|---|---|---|
| **Agonía** | Dinero operativo | Clic, edificios | Edificios, mantenimiento, salarios, Tributo, gacha |
| **Almas** | Capital estratégico | Pactos, hitos | Instituciones, forja, contratación |
| **Energía** | Capacidad (no se acumula) | Edificios e infraestructura generadora | La consumen los edificios; si falta, baja su eficiencia |
| **Legado** | Moneda permanente | Fin de partida | Árbol de la dinastía |

El reparto entre Agonía y Almas es una propuesta. Lo que pediste de forma explícita es que el gacha compita con los edificios por el mismo dinero, y por eso se paga en Agonía. **[D5]**

Las "almas" del prestigio actual pasan a llamarse **Legado**, para que "almas" quede libre para los Pactos.

### 4.3 Economía: ingresos, gastos y bancarrota

**[BRIEF]** El jugador ve en todo momento ingresos, gastos, producción neta, reservas y proyección.

**Libro mayor.** Cada sistema registra sus partidas de ingreso y gasto con una categoría. El panel de finanzas solo lee el libro. Añadir una fuente nueva no obliga a tocar el panel.

**Gastos recurrentes** (se cobran de forma continua, para que el neto sea visible en vivo):

- Mantenimiento de edificios.
- Salarios de personajes.
- Costos de funcionamiento de instituciones.
- Obligaciones de contratos.
- Intereses de la deuda.

La energía se trata como capacidad y no como gasto en dinero: es otro tipo de límite, y evita que todo se reduzca a una sola cifra.

**Números rojos y deuda.** Si las reservas llegan a cero, se abre una línea de crédito con interés y con un límite en proporción a los activos. El jugador también puede pedir préstamos por decisión propia: es una palanca de riesgo.

**Bancarrota.** Se declara cuando la deuda supera el límite o no puede pagarse el Tributo ni refinanciarlo. Siempre va precedida de avisos y de al menos un ciclo de margen.

**Herramientas para reaccionar [BRIEF]:** suspender edificios (dejan de producir y pagan mucho menos), vender activos con pérdida, despedir personal, cancelar contratos con penalización, pedir crédito, cambiar leyes.

**Qué hace que un edificio poderoso sea mala inversión.** No su precio, sino lo que exige para funcionar: energía, personal y un mantenimiento que solo compensa si el resto del imperio lo acompaña.

### 4.4 Presión creciente: Tributo y Círculos

**[PROPUESTA]** Es la pieza que falta en el planteamiento original (problema P1).

- El infierno se organiza en **Círculos**. La partida empieza en el primero.
- En cada cierre de ciclo se paga un **Tributo** a la jerarquía infernal, que crece con el Círculo alcanzado y con el tamaño del imperio.
- **Expandirse** a otro Círculo exige cumplir una condición y un pago. A cambio abre nuevos edificios, instituciones y oportunidades, y eleva el Tributo.
- No expandirse es posible, pero limita el crecimiento.

Así la expansión es a la vez la recompensa y el riesgo, que es justo el espíritu de tu punto 4.

**Objetivo superior [BRIEF].** Conquistar todos los Círculos: en ese momento es el jugador quien cobra el Tributo. Puede cerrar la partida como victoria o continuar en un modo sin fin cada vez más exigente. **[D3]**

La Infraestructura actual, que ya es una escala de niveles con requisitos, sirve como base técnica.

### 4.5 Pecados y manifestaciones

**[BRIEF]** Los siete pecados son familias de estrategias. Al empezar se ofrecen tres manifestaciones al azar y se elige una. Durante la partida pueden incorporarse más.

Cada manifestación se define con tres partes:

1. **Una regla** que cambia cómo se juega.
2. **Una ventaja** numérica coherente con esa regla.
3. **Un costo o límite**, para que elegirla sea renunciar a algo.

Ejemplo de forma, no de contenido definitivo: *Avaricia acumulativa* — las reservas sin gastar generan interés (regla); el interés crece con los ciclos sin compras (ventaja); cada compra reinicia ese contador (costo).

**Etiquetas.** Cada manifestación, objeto, personaje y contrato lleva etiquetas (pecado, oficio, tipo). Las sinergias se escriben sobre etiquetas ("por cada objeto de Gula equipado…"), no sobre nombres concretos. Así el contenido nuevo combina solo con el existente.

**Cuándo se obtienen más.** En hitos de expansión, como oportunidad del cierre de ciclo. No en el gacha, para que no se diluyan.

Los 28 aspectos de pecado del gacha actual se reaprovechan como punto de partida, añadiéndoles regla y costo.

### 4.6 Objetos: una sola taxonomía

Todo lo que entrega el gacha comparte la misma estructura: identificador, tipo, rareza, etiquetas, efectos y condición de desbloqueo.

| Tipo | Dónde se usa |
|---|---|
| Runa | Ranura de un edificio |
| Aspecto de edificio | Ranura única de un edificio; cambia su funcionamiento |
| Personaje | Un puesto (sección 4.9) |
| Equipamiento | Una de las cinco ranuras de un personaje |
| Contrato | El tablero de Pactos |
| Catalizador o material | Forja; acelerar procesos |
| Oportunidad | Se resuelve al obtenerla |

**Rarezas [BRIEF]:** común, raro, mítico, legendario.

**Utilidad de lo común [BRIEF].** Tres vías: son la materia prima de la forja, las sinergias cuentan cantidad de etiquetas y no rareza, y algunos efectos comunes son condición de otros más raros.

### 4.7 Gacha

- **Costo:** Agonía, con un precio que crece con el tamaño del imperio para que la tirada sea siempre una decisión.
- **Rotaciones [BRIEF]:** personajes y equipamiento; runas y aspectos; accesorios y artefactos; contratos y oportunidades.
- **Calendario:** visible varios ciclos por adelantado.
- **Transparencia:** probabilidades publicadas dentro del juego.
- **Formato de tirada:** tres opciones, se elige una. **[D7]**

### 4.8 Edificios: runas y aspectos

**[BRIEF]** Cinco ranuras de runa y una de aspecto por edificio.

- Las **runas** ajustan: producción, consumo, mantenimiento, velocidad, eficiencia, sinergias.
- El **aspecto** transforma: cambia qué hace el edificio. Ejemplo de forma: un edificio que deja de producir Agonía y pasa a generar energía.

Las ranuras se abren de forma progresiva. **[D10]**

### 4.9 Personajes, equipamiento y puestos

**[BRIEF]** Personajes con cinco ranuras: sombrero, vestimenta, botas, arma y accesorio.

**[PROPUESTA] Puestos.** Es el mecanismo que une a los personajes con todo lo demás: un personaje no hace nada hasta que se le asigna un puesto.

| Puesto | Efecto |
|---|---|
| Gerente de un edificio | Potencia ese edificio |
| Agente de un contrato | Mejora su rendimiento |
| Cargo en una institución | Habilita o mejora sus acciones |

Los puestos son limitados y los personajes cobran salario: tener muchos es un gasto.

**"Un común bien equipado supera a un legendario incompatible" [BRIEF].** Se consigue con afinidades por etiqueta: el equipamiento rinde más cuando coincide con el personaje, el puesto y las manifestaciones activas. La rareza sube el techo; la afinidad decide cuánto se aprovecha.

### 4.10 Pactos infernales

**[BRIEF]** Tablero administrativo de contratos con mortales. No es un minijuego de acción.

Cada contrato tiene cliente, rareza, duración, producción de almas, costo de activación, condiciones, afinidades y modificadores.

- Ocupa un espacio del tablero durante su duración; los espacios son limitados.
- Se le asigna un agente.
- Puede tener condiciones que añaden riesgo. Ejemplo de forma: "rinde el doble si no tienes deuda; se rompe si la tienes".

Es la fuente principal de Almas.

### 4.11 Forja

**[BRIEF]** Consumir objetos para fabricar otros de mayor rareza, con espera y aceleración.

**[PROPUESTA]** Respuestas a lo que pediste analizar:

- **¿Garantizar la subida de rareza?** Sí. El azar ya está en la tirada; la forja es la herramienta para corregir la mala suerte.
- **¿Elegir categoría?** Sí. El resultado es de la misma categoría que los materiales; el objeto concreto es aleatorio dentro de ella.
- **¿Recetas?** Sí, como capa posterior: recetas descubiertas mediante Investigación que dan un objeto concreto.

La espera corre en tiempo de partida (problema P8). Mientras se forja, el imperio sigue pagando gastos: ahí está la decisión.

### 4.12 Instituciones

**[BRIEF]** No todos los edificios tienen minijuego. Las instituciones enriquecen la administración y se conectan entre sí.

| Institución | Valoración | Costo | Orden sugerido |
|---|---|---|---|
| **Consejo (político)** | Muy alta. Una ley es "ventaja a cambio de restricción", lo mismo que una manifestación, y se apoya en lo ya construido | Bajo | 1.º |
| **Investigación** | Alta. Reaprovecha las mejoras generales y da recetas a la forja | Bajo | 2.º |
| **Red de energía (hidráulico)** | Alta. Convierte la energía en reparto con prioridades entre sectores | Medio | 3.º |
| **Culto (religioso)** | Media. Los rituales son las acciones activas del jugador, con costo en almas. Hay que diferenciarlo bien del Consejo: leyes permanentes frente a rituales temporales | Medio | 4.º |
| **Bolsa** | Media. Necesita bienes que comprar y vender; con pocos recursos queda vacía. Es la que más riesgo tiene de convertirse en un minijuego aislado | Alto | 5.º |
| **Urbanismo** | Alta en potencial, pero es casi otro juego | Muy alto | Distritos abstractos primero **[D11]** |

Cada institución se desbloquea al alcanzar un Círculo y tiene costo de funcionamiento.

### 4.13 Oportunidades y eventos

- Las **almas errantes** se conservan: recompensa por prestar atención.
- Se añaden **oportunidades con elección** en los cierres de ciclo: dos o tres opciones con costo y beneficio a la vista.
- Ninguna oportunidad perjudica sin haber sido aceptada (problema P14).

---

## 5. Relaciones y dependencias entre sistemas

| Sistema | Necesita | Entrega a |
|---|---|---|
| Reloj de partida y ciclos | — | Todos |
| Libro mayor | Reloj | Panel de finanzas, bancarrota, puntuación |
| Edificios | Agonía, energía | Agonía, gastos de mantenimiento |
| Tributo y Círculos | Libro mayor, edificios | Presión, desbloqueo de edificios e instituciones |
| Manifestaciones | Modificadores, reglas, etiquetas | Todos (cambian reglas) |
| Gacha | Agonía, bolsa de desbloqueos | Objetos |
| Inventario de objetos | Gacha, forja | Runas, aspectos, personajes, equipo, contratos |
| Runas y aspectos | Inventario | Edificios |
| Personajes y equipo | Inventario, salarios | Puestos |
| Puestos | Personajes | Edificios, Pactos, instituciones |
| Pactos | Contratos, agentes | Almas |
| Forja | Objetos, almas, tiempo | Objetos mejores |
| Instituciones | Círculos, almas, cargos | Leyes, investigación, reparto de energía |
| Oportunidades | Ciclos | Manifestaciones, objetos, riesgos aceptados |
| Fin de partida | Libro mayor, hitos | Legado |
| Legado y desbloqueos | Fin de partida, desafíos | Bolsa del gacha, cartas iniciales, opciones |

**Orden de construcción que se deduce de la tabla:** reloj → libro mayor → edificios con gastos → Tributo → fin de partida → manifestaciones → inventario → gacha → runas → personajes y puestos → Pactos → forja → instituciones.

---

## 6. Bucles de juego

### 6.1 Una partida

1. **Preparación.** Se eligen las mejoras de legado activas.
2. **Elección.** Tres cartas de manifestación; se escoge una.
3. **Arranque.** Primer Círculo, infraestructura básica, clic y primeros edificios.
4. **Ciclo (se repite):**
   - Ingresos y gastos corren de forma continua.
   - El jugador compra, suspende, equipa, asigna puestos, activa contratos, tira en el gacha, forja y legisla.
   - **Cierre:** Tributo, informe, rotación del gacha, oportunidad.
5. **Expansión.** Al cumplir la condición, puede pasar al siguiente Círculo.
6. **Crisis.** Números rojos, deuda y avisos; el jugador reacciona o cae.
7. **Final.** Bancarrota, abdicación o conquista total.
8. **Balance.** Pantalla de resultados: hitos, causa de la caída, Legado obtenido, desafíos cumplidos y desbloqueos.

### 6.2 Entre partidas

1. Se suma el **Legado**.
2. Se registran los **desafíos** cumplidos y lo que desbloquean.
3. Se actualiza el **Códice** (lo descubierto: objetos, sinergias, clientes).
4. Se reclaman los **proyectos del legado** terminados.
5. Se gasta Legado en el **árbol de la dinastía**.
6. Nueva partida.

**Narrativa.** Recomiendo la dinastía: explica por qué se hereda conocimiento y no el imperio, y no añade reglas. Los viajes temporales invitan a preguntarse por qué no se evita la bancarrota. **[D13]**

---

## 7. Las tres capas de progresión

| | De la partida | Permanente | Fuera de línea |
|---|---|---|---|
| **Qué incluye** | Agonía, almas, edificios, runas, aspectos, personajes, equipo, contratos, leyes, investigación, manifestaciones activas, Círculo alcanzado | Legado, árbol de la dinastía, desbloqueos, desafíos, Códice, estadísticas, opciones | Proyectos del legado |
| **Cuándo se pierde** | Al terminar la partida | Nunca | — |
| **Con el juego cerrado** | Congelado por completo | No cambia | Avanza, con tope |
| **Para qué sirve** | Construir la estrategia de esta partida | Ampliar lo que puede ocurrir | Mantener el componente idle sin tocar la partida |

**Desbloquear no es recibir [BRIEF].** Un desbloqueo añade algo a lo que puede salir en futuras partidas.

**Proyectos del legado [PROPUESTA].** Trabajos largos que se encargan entre partidas (por ejemplo, investigar una carta inicial nueva). Avanzan con el juego cerrado, tienen tope de acumulación y su resultado se reclama a mano. Nunca modifican una partida en curso.

---

## 8. Arquitectura técnica

### 8.1 Principios

1. **Modular:** cada sistema en su carpeta, con su catálogo de datos y sus pruebas.
2. **Basada en datos:** añadir contenido no requiere programar, salvo una regla nueva.
3. **Lógica separada de Unity:** el estado y las reglas de la partida son clases sin dependencia del motor.
4. **Determinista:** misma semilla y mismas decisiones dan la misma partida.
5. **Sin reescrituras:** se extrae y se adapta lo que hay.

### 8.2 Capas

| Capa | Contenido | Estado |
|---|---|---|
| **Núcleo de partida** | Estado de la partida, reloj, libro mayor, reglas. Sin Unity | Nuevo |
| **Gestores** | Adaptadores de Unity que hacen avanzar el núcleo y lo exponen a la interfaz | Los actuales, adelgazados |
| **Contenido** | Catálogos de datos | Ampliación de los actuales |
| **Perfil** | Legado, desbloqueos, Códice, proyectos | Nuevo |
| **Interfaz** | Paneles generados | Ampliación |

La separación del núcleo permite que las pruebas y el simulador jueguen miles de partidas en segundos, que es la única forma realista de equilibrar una economía con bancarrota.

### 8.3 Cómo se describen los efectos

Tres mecanismos, del más barato al más caro:

1. **Modificadores numéricos** (ya existen). Estadística, operación, valor y ámbito. Se amplían las estadísticas y los ámbitos.
2. **Disparadores.** "Cuando ocurra X, haz Y." Lista cerrada de sucesos (compra, cierre de ciclo, tirada, contrato terminado, clic, suspensión) y de efectos (dar recurso, modificador temporal, generar objeto).
3. **Reglas.** Interruptores que los sistemas consultan ("los edificios suspendidos no pagan mantenimiento"). Cada una requiere un punto de consulta en el código.

Las **etiquetas** permiten que los tres se refieran a grupos en vez de a elementos concretos.

Las descripciones se siguen generando solas a partir de los datos, como ahora.

### 8.4 Datos

- Una definición base común para todos los objetos (sección 4.6).
- Un catálogo por tipo: manifestaciones, runas, aspectos, personajes, equipamiento, contratos, leyes, desafíos, oportunidades.
- Identificadores estables y textos por clave de idioma.
- La prueba que hoy avisa de identificadores repetidos y textos faltantes se extiende a los catálogos nuevos.

### 8.5 Guardado

Formato versión 5, con tres bloques independientes:

- **Perfil:** permanente.
- **Partida:** puede no existir. Incluye la semilla y el estado del azar.
- **Proyectos del legado:** con su marca de tiempo.

Migración desde la versión 4: se conservan estadísticas y opciones; la partida idle antigua no se convierte. Como el juego no se ha publicado, no hay partidas de jugadores que proteger.

### 8.6 Azar

Un generador por partida, con flujos separados (cartas, gacha, oportunidades), para que una tirada no altere las cartas futuras. Su estado se guarda.

### 8.7 Verificación

- Pruebas de lógica del núcleo en cada fase.
- Pruebas de partida completa en la escena real.
- **Jugadores automáticos** en el simulador (prudente, temerario, especialista) para detectar estrategias dominantes y partidas imposibles.

---

## 9. Plan por fases

Cada fase termina con algo jugable, con pruebas en verde y con una pregunta de validación. Si la respuesta es "no", se corrige antes de seguir.

| Fase | Contenido | Pregunta de validación |
|---|---|---|
| **0. Acuerdos** | Aprobar este documento y las decisiones. Conservar el idle actual en una etiqueta de git | — |
| **1. Núcleo económico** | Reloj y ciclos, libro mayor, mantenimiento, suspender y vender, deuda, bancarrota, Tributo con pocos Círculos, panel de finanzas, pantalla de fin de partida, partida congelada al cerrar | ¿Hay decisiones interesantes? ¿Se entiende por qué quebré? |
| **2. Variedad** | Manifestaciones de dos o tres pecados con elección inicial, oportunidades con elección, Legado y primeros desafíos | ¿Dos partidas seguidas se sienten distintas? |
| **3. Objetos y gacha** | Inventario, runas, rotaciones, forja básica | ¿Tirar en el gacha es una apuesta real frente a comprar edificios? |
| **4. Personajes y Pactos** | Personajes, equipamiento, puestos, contratos y almas | ¿Aparecen combinaciones que no estaban previstas? |
| **5. Instituciones** | Consejo, Investigación y Red de energía, en ese orden | ¿Se conectan entre sí o se sienten aparte? |
| **6. Contenido y pulido** | Resto de pecados y objetos, desafíos, balance con jugadores automáticos, interfaz y arte definitivos | ¿Aguanta decenas de horas? |
| **7. Steam** | Como acordamos: al final y consultándote | — |

Las fases 1 y 2 juntas son el **prototipo**: responden a si el juego es divertido y rejugable sin haber construido todavía gacha, personajes ni instituciones. Durante ese tramo el gacha actual queda desactivado.

---

## 10. Decisiones

Las decisiones D1 a D13 quedaron **aprobadas el 2026-12-25** con la recomendación de la tabla. La D14 se respondió el mismo día.

| N.º | Decisión | Recomendación aprobada |
|---|---|---|
| **D1** | ¿Cómo crece la presión económica? | Tributo creciente por Círculos (sección 4.4) |
| **D2** | ¿Se puede terminar una partida sin quebrar? | Sí, con abdicación; prestigio según hitos alcanzados |
| **D3** | ¿Qué pasa al conquistar todo el infierno? | Victoria, con modo sin fin opcional |
| **D4** | ¿Qué objetos sobreviven a la partida? | Ninguno por defecto; herencia muy limitada como mejora del legado |
| **D5** | ¿Con qué se paga el gacha y para qué sirven las almas? | Gacha en Agonía; almas para instituciones, forja y contratación; se retiran los óbolos |
| **D6** | ¿Cómo rota el gacha? | Por ciclos de partida, con calendario visible |
| **D7** | ¿Cómo es una tirada? | Tres opciones, se elige una |
| **D8** | ¿Qué avanza con el juego cerrado? | Solo los proyectos del legado; forja y contratos corren en tiempo de partida |
| **D9** | ¿Qué hacemos con el prestigio y el idle actuales? | Sustituir el prestigio por Legado de opciones; guardar el idle actual en una etiqueta de git |
| **D10** | ¿Cuántas ranuras por edificio? | Hasta 5 runas y 1 aspecto, abiertas de forma progresiva |
| **D11** | ¿Urbanismo con mapa? | Distritos abstractos primero; mapa solo si el juego lo pide después |
| **D12** | ¿Alcance del prototipo? | Fases 1 y 2, sin gacha nuevo ni personajes |
| **D13** | ¿Narrativa del relevo? | Dinastía |
| **D14** | ¿Cuánto debe durar una partida típica? | **Una o dos horas** (respondida el 2026-12-25). Ciclos de 120 segundos; una partida ganadora ronda la hora y una que llega lejos y quiebra, la hora y media |

---

## 11. Riesgos abiertos

- **Balance.** Una economía con bancarrota es mucho más sensible que un idle. Sin jugadores automáticos no se puede afinar.
- **Volumen de contenido.** Manifestaciones, objetos, personajes, contratos y leyes suman cientos de piezas con texto en dos idiomas.
- **Interfaz.** El juego pasa de una lista de edificios a un panel de gestión; la interfaz base actual sirve para el prototipo, no para el juego final.
- **Aprendizaje.** Muchos sistemas enlazados exigen presentarlos de uno en uno, ligados a los Círculos.

---

## 12. Estado de implementación

### Fase 0 — hecha

- Decisiones D1 a D13 aprobadas.
- El idle clásico quedó guardado en la etiqueta de git `idle-clasico` (commit `9e640d6`).

### Fase 1 (núcleo económico) — hecha, pendiente de que la juegues

**Qué se puede hacer ya:**

- Jugar una partida con reloj propio y ciclos; se puede pausar.
- Ver ingresos, mantenimiento, intereses, neto, Tributo próximo y proyección en la pestaña Finanzas y, resumidos, en la Oficina.
- Suspender y vender edificios.
- Pedir crédito y pagar deuda.
- Expandirse por cuatro Círculos y conquistar el último.
- Quebrar, tras un aviso con la partida en pausa, o abdicar.
- Ver el resultado, recibir Legado y empezar una administración nueva.
- Cerrar el juego: la partida queda congelada.

**Qué quedó desactivado mientras dura el prototipo (D12):** el gacha, el prestigio voluntario y el bono permanente de los logros. Su código sigue en el proyecto; solo se quitaron sus pestañas.

**Qué no hace todavía:** el Legado se acumula pero aún no se puede gastar (fase 2), y no hay manifestaciones ni oportunidades.

### Cómo funciona lo construido

| Regla | Cómo quedó |
|---|---|
| **Ritmo de la partida** | Cada edificio produce su valor base multiplicado por un ritmo general y por una aceleración que crece con cada edificio. Sin eso, recorrer los 21 edificios llevaba decenas de horas |
| **Mantenimiento** | Cada unidad cuesta una parte de su producción base: poca en los primeros edificios y más en los últimos. Las mejoras locales lo encarecen, pero menos de lo que suben la producción |
| **Suspender** | El edificio deja de producir y paga solo una parte del mantenimiento |
| **Vender** | Se recupera una parte del costo; se vende primero la unidad más cara |
| **Tributo** | En cada cierre se paga un porcentaje de la producción **máxima** alcanzada en la partida. Ese porcentaje sube en cada cierre y vuelve a empezar al expandirse |
| **Deuda** | Lo que no se pueda pagar pasa a deuda sola, con interés. También se puede pedir crédito, hasta un límite proporcional al valor de reventa de los edificios |
| **Bancarrota** | La deuda supera el límite en dos cierres seguidos. El primero avisa y pausa |
| **Expansión** | Exige un número de edificios y un pago. Abre los edificios del Círculo siguiente |
| **Legado** | Depende del Círculo alcanzado y de los ciclos completados, más un extra por conquistar. No depende de cómo acabe la partida |

**Por qué el Tributo es un porcentaje y no una cifra.** Se ajusta solo al tamaño de cada imperio, es fácil de leer ("el 14 % de lo que produces") y no hay que recalcularlo cada vez que cambie el balance. Al medirse sobre el máximo alcanzado, suspender edificios no sirve para esquivarlo.

### Números provisionales

Todos están en el asset `Assets/Cliker/Datos/ConfiguracionPartida.asset` y se cambian sin tocar código. Salen de `Tools/simular_partida.py`, no de jugar.

| Valor | Provisional | Para qué sirve |
|---|---|---|
| Duración del ciclo | 120 s | Marca el pulso de la partida. Sale de la D14: unos 30 cierres en una hora |
| Ritmo de producción | ×3 | Acelera toda la partida por igual. Bajó de ×5 para estirar la partida sin añadir cierres |
| Aceleración por edificio | ×1,9 | Acorta la distancia entre edificios |
| Mantenimiento | 15 % a 60 % de la producción base | Hace que un edificio caro sin mejoras rinda poco |
| Encarecimiento por mejora local | ×1,6 | La producción sube ×2, así que mejorar siempre compensa |
| Mantenimiento suspendido | 25 % | Suspender ahorra, pero no sale gratis |
| Reembolso por venta | 50 % | Vender es una salida de emergencia con pérdida |
| Límite de crédito | 50 % del valor de reventa | Endeudarse exige tener con qué responder |
| Interés | 10 % por ciclo | La deuda no se puede dejar crecer |
| Tasa inicial del Tributo | 10 % a 16 %, según el Círculo | Cada Círculo exige más |
| Subida de la tasa | 12 % por ciclo | A los veinte ciclos en un Círculo supera toda la producción |

Con estos valores, el simulador da:

- Un jugador automático eficiente conquista los cuatro Círculos en unos 55 minutos (27 ciclos).
- Uno algo más lento, que decide cada 3 segundos, conquista en 1 hora y 2 minutos.
- Uno claramente lento, que compra una cosa cada 4 segundos, llega al cuarto Círculo y quiebra a la hora y media.
- Uno que deja de jugar a los 15 minutos quiebra a 1 hora y 12 minutos.
- Uno que nunca se expande quiebra a 1 hora y 4 minutos.

Con los valores anteriores (ciclos de 90 s y ritmo ×5) la conquista llegaba a los 36 minutos, demasiado pronto para la D14.

El margen entre ganar y quebrar es estrecho: el jugador lento pierde. Para una primera partida de un roguelite es aceptable, pero es lo primero que hay que mirar al jugar. El simulador es una aproximación (no modela clics ni eventos), así que estos tiempos solo sirven para comprobar que la presión existe, que se puede ganar y que la duración cae en el rango pedido.

### Pruebas

- 108 de lógica, de las que 22 son nuevas para la partida.
- 6 de partida completa en la escena real: recorren clic, compras, mantenimiento, suspensión, venta, cierre de ciclo, crédito, expansión, aviso de quiebra, bancarrota y nueva administración.
- Las capturas de cada pantalla quedan en `Logs/Capturas`.

### Lo que hay que validar jugando

Las preguntas de la fase 1 (sección 9) solo se responden jugando:

1. ¿Hay decisiones interesantes, o siempre conviene lo mismo?
2. ¿Se entiende por qué se quiebra?
3. ¿El ritmo se siente bien, o es demasiado rápido o lento?

---

## Glosario

| Término | Significado |
|---|---|
| Partida | Una administración completa, desde la elección inicial hasta su final |
| Ciclo | Periodo fiscal de la partida; termina con un cierre |
| Tributo | Pago obligatorio en cada cierre, creciente |
| Círculo | Nivel de expansión del imperio |
| Manifestación | Variante de un pecado que cambia las reglas de la partida |
| Etiqueta | Marca que agrupa contenido para las sinergias |
| Puesto | Lugar donde trabaja un personaje |
| Pacto | Contrato con un mortal que produce almas |
| Legado | Moneda permanente obtenida al terminar una partida |
| Proyecto del legado | Trabajo permanente que avanza con el juego cerrado |
| Códice | Registro permanente de lo descubierto |
