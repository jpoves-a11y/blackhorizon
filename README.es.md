# Black Horizon

[English](README.md)

Un juego de aviación militar para iPhone, hecho con Unity 6.3: una campaña con historia y un mundo abierto en torno al ficticio mar de
Asteria, en el año 2034. El juego completo está diseñado en [`docs`](docs). Hoy se pueden jugar dos cosas, en español o en inglés:

- **La historia**, desde la primera página hasta uno de sus cuatro finales: un prólogo, dieciséis capítulos y un epílogo con veintiún vuelos, contados con
  voces, caras, vídeos cortos y decisiones que la gente recuerda.
- **El vuelo libre** con un caza sobre 65 por 65 kilómetros de costa e islas, desde el despegue hasta un aterrizaje con nota, con objetivos y cazas
  enemigos por el camino.

![Despegue con poscombustión hacia la puesta de sol](docs/pictures/takeoff.jpg)

| ![El cañón contra un caza enemigo, visto desde la cabina sobre la costa](docs/pictures/cockpit.jpg) | ![Dos cazas enemigos sobre el mar al atardecer, con el anillo completo y los botones en verde](docs/pictures/fight.jpg) |
| --- | --- |

*Imágenes de la [vista previa para el navegador](preview/README.md), que usa el mismo código de vuelo, los mismos modelos y el mismo sombreado
que el juego.*

## Estado del proyecto

| | |
| --- | --- |
| **Funciona** | Modelo de vuelo, cuatro formas de pilotar, despegue, aterrizaje, accidentes en los que el avión se rompe por donde se da, cañón, misiles, bombas y bengalas contra objetivos en tierra y en el mar y contra cazas enemigos que llegan por oleadas, con tres niveles de dificultad, daños que se ven y se notan, una pantalla de vuelo sencilla con un minimapa y otra completa, pantallas de cabina, tres cámaras y una vista del suelo para la bomba, día y noche, viento, pista mojada, un primer vuelo guiado que lo enseña todo, dos idiomas |
| | La historia entera: su guion, veintiún vuelos con gente a tu lado a la que seguir, escoltar y proteger, decisiones con consecuencias, cuatro finales, todas las frases habladas en los dos idiomas, veintiuna personas con caras que hablan, parpadean y cambian de gesto, ochenta y nueve vídeos cortos, música y un libro que lo recuerda todo |
| **Comprobado con** | 1.530 pruebas automáticas, y en la vista previa |
| **Escrito, sin ejecutar todavía** | El proyecto de Unity. Su código compila con Unity 6.3 y sus shaders compilan para Metal, pero no se ha abierto en el editor de Unity ni en un iPhone, porque no había ninguno disponible. En la primera apertura puede aparecer algo por corregir |
| **Provisional** | Todos los sonidos y la música; las voces, que las pone un ordenador; el piloto, los árboles, el icono de la app |
| **Hitos posteriores** | Otros aviones que pilotar, compañeros de escuadrón fuera de la historia, la base explorable, el mundo abierto vivo |

Los detalles están en la [hoja de ruta](docs/DEVELOPMENT_ROADMAP.md) y en el [informe del hito](docs/MILESTONE_1_REPORT.md). Los documentos de `docs` están en inglés.

## Qué necesitas

- **Unity Hub** y **Unity 6000.3.31f1** (Unity 6.3 LTS) con el módulo **iOS Build Support**. Basta con la licencia gratuita Personal.
- **Para el iPhone:** un Mac con Xcode, un iPhone 11 o posterior con iOS 16 o posterior y un Apple ID. Con un Apple ID gratuito puedes usar
  el juego en tu propio teléfono durante siete días cada vez. TestFlight y la App Store exigen el Apple Developer Program, que es de pago.
- **Para jugar solo en el editor,** también debería servir un PC con Windows.

## Abrir el proyecto

1. Clona el repositorio.
2. En Unity Hub elige **Add > Add project from disk** y selecciona la carpeta. Si falta la versión de Unity, Hub ofrece instalarla. Marca
   ahí **iOS Build Support**.
3. Abre el proyecto. La primera vez tarda varios minutos: Unity descarga sus paquetes, importa los modelos y las texturas, y después el
   proyecto se configura solo. La consola termina con *«Black Horizon: the project is complete.»* Si en su lugar muestra errores, mira
   [Si algo falla](#si-algo-falla).
4. Abre la vista **Game**, elige como tamaño un iPhone en horizontal y pulsa **Play**. La vista Scene se queda vacía, porque el juego
   dibuja su mundo por su cuenta.
5. Haz commit de lo que Unity añadió: `Packages/packages-lock.json`, los archivos nuevos de `ProjectSettings`, los `.meta` modificados y
   las carpetas `Content` y `Scenes` de `Assets/BlackHorizon`.

## Instalarlo en un iPhone

1. En Unity abre **Edit > Project Settings > Player**, la pestaña de iOS, **Other Settings**. En **Identification** escribe tu propio
   **Bundle Identifier** (por ejemplo `com.tunombre.blackhorizon`) y, si lo conoces, tu **Signing Team ID**.
2. Elige **Black Horizon > Build for iPhone**. El primer clic convierte el proyecto a iOS; el segundo lo compila.
3. Abre `Builds/iOS/Unity-iPhone.xcodeproj` en Xcode. Si el equipo sigue vacío, elígelo en **Signing & Capabilities**.
4. Conecta el teléfono y activa **Ajustes > Privacidad y seguridad > Modo de desarrollador**. Esa opción solo aparece después de que Xcode
   haya visto el teléfono una vez.
5. Elige el teléfono en la parte superior de Xcode y pulsa **Run**. Con un Apple ID gratuito, confía en tu certificado en el teléfono, en
   **Ajustes > General > VPN y gestión de dispositivos**.

En un servidor: `Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod BlackHorizon.Game.Editor.PhoneBuild.Run`

## Cómo se juega

**Historia** empieza por el prólogo y después sigue donde la dejaste. **Primer vuelo** enseña a volar paso a paso, armas incluidas. **Vuelo libre** permite
elegir el inicio, la hora del día y la meteorología. El idioma se cambia en la parte superior del menú principal o en **Ajustes**.

**La historia** solo pide toques y, de vez en cuando, una respuesta. Un toque escribe el resto de la frase y el siguiente pasa la página. Con **Auto** las
páginas pasan solas, y en **Menú** se puede saltar una escena que ya conoces. En vuelo hay un solo objetivo cada vez, escrito arriba, y una flecha indica el
camino. Si fallas, empiezas otra vez desde el último punto seguro, y a partir de la segunda vez puedes seguir sin ese vuelo. La gente recuerda lo que
decides y cómo vuelas: algunas cosas solo se las dicen a alguien de quien se fían. **Historia**, en el menú principal, abre un libro con lo que ha pasado,
quién es quién, lo que se ha probado y los finales que has visto. Cada capítulo se puede volver a jugar desde el principio.

| Pilotaje | Cómo funciona |
| --- | --- |
| **Arcade** (por defecto) | Solo el joystick, abajo a la izquierda. A los lados vira, rápido y sin perder altura ni velocidad; hacia abajo sube el morro y hacia arriba lo baja; tres segundos abajo del todo y hace un rizo. Al soltarlo, el avión sigue hacia donde apunta, subiendo, bajando o nivelado; solo las alas se ponen rectas |
| **Simulación** | El joystick mueve la palanca del avión y solo decide la física: tú ladeas y tiras |
| **Avanzado** | Lo mismo con pedales y frenos separados, y sin ninguna ayuda |
| **Inclinación** | Simulación con el teléfono como palanca de mando. El botón de arriba a la izquierda toma la posición actual como neutra |

El joystick aparece donde pongas el pulgar. Un dedo en el resto de la imagen solo sirve para mirar alrededor.

Si quieres que también siga girando al soltar el joystick, activa **Seguir girando al soltar el joystick**.

La potencia está en el borde derecho; empújala más allá del tope para encender la poscombustión. En Arcade fija la velocidad, y el motor lleva el
avión hasta ella: subir muy empinado cuesta velocidad, salvo con la poscombustión. **FRENO** frena con mucha fuerza. Si lo mantienes el tiempo
suficiente, o si cierras la potencia, la velocidad baja hasta cero y el avión cae en picado. Suelta el freno y sube la potencia, y se recupera solo unos
400 metros más abajo.

**Para aterrizar**, pon la pista delante, toca **TREN** y suelta el joystick: el avión frena, aterriza y se detiene solo. Si prefieres aterrizar tú,
desactiva **Ayuda al aterrizar**.

**Armas.** En el aire aparecen cuatro botones junto al pulgar derecho. Vuela de forma que un objetivo quede dentro del círculo; el juego apunta por ti
y un botón se pone verde cuando es el momento:

| Botón | Cómo se usa |
| --- | --- |
| **CAÑÓN** | Mantenlo pulsado. Acierta a lo que esté dentro del círculo y lo bastante cerca |
| **MISIL** | Tócalo cuando el anillo del objetivo esté completo |
| **BOMBA** | Vuela hasta el objetivo: la bomba solo cae cerca del avión. Mantén el botón para mirar al suelo, donde una valla avanza contigo. El joystick mueve la marca dentro de ella, y cuando la valla se pone verde hay un objetivo en la marca. Al soltar, ves caer la bomba; si deslizas el dedo hacia un lado, no hay bomba. O toca el botón cuando esté en verde: la tira al momento |
| **BENGALAS** | Tócalo cuando venga un misil. También sirve girar fuerte justo antes de que llegue |

Hay trece objetivos en dos islas y en el mar, y una flecha indica el camino al más cercano. Lo que gastas vuelve solo, y de golpe si te paras en la
base.

Los **cazas enemigos** llegan en todos los vuelos, primero uno y después de dos en dos, con pausas entre oleadas y nunca mientras despegas o aterrizas.
No hay que buscarlos: te adelantan, se quedan delante y la flecha los señala. Las armas funcionan igual con ellos. Gira cuando uno te dispare. En
**Normal** y **Difícil** también se ponen detrás de ti y se quedan ahí: gira fuerte o frena, y el que te sigue te adelanta y queda justo en tu círculo.
En **Ajustes > Cazas enemigos** eliges entre **Fácil**, **Normal** y **Difícil**, donde vienen hasta tres a la vez y atacan dos.

**Contra todo lo sólido se puede chocar.** Si tocas el suelo, el mar, un árbol o un edificio, lo que se rompe depende de con qué te das: sin una punta del
ala o parte de la cola el avión vuela torcido y puedes volver a casa; sin un ala, cae. Se ve venir: la parte dañada echa humo, pierde flaps y otras
piezas, y arde cuando está a punto de ceder. Aterriza, párate y se repara. Si prefieres no estrellarte, activa **Protección contra el suelo**; con ella el
avión tampoco se queda sin velocidad.

**Los daños se notan,** y dependen de dónde te den. Una sola ráfaga no hace nada. A partir de ahí, un ala dañada tira del avión hacia su lado y le quita
potencia; el motor le quita mucha más; con la cola dañada el morro se cae poco a poco; con el timón dañado el avión se balancea de lado a lado; y con el
morro dañado el anillo del misil tarda más. La pantalla dice qué está dañado y qué provoca. El joystick siempre puede más, así que puedes seguir y volver a
casa.

En **Ajustes** están también la **Pantalla de vuelo**, sencilla con km/h y metros o completa con todos los instrumentos, y su **Transparencia**, el
tamaño, la sensibilidad y el sentido del joystick y los controles para zurdos; **Colocar los controles** lleva cada uno a donde lo quieran tus pulgares.
La forma de pilotar se puede cambiar en pleno vuelo desde la pausa.

| | Teclado | Mando |
| --- | --- | --- |
| Pilotar | Flechas o W A S D | Joystick izquierdo |
| Timón | Q, E | Botones superiores |
| Más o menos potencia | Mayús, Z | Gatillo derecho, izquierdo |
| Frenos | Espacio | B |
| Tren de aterrizaje | G | A |
| Cañón | F | X |
| Misil | V | Pulsar el joystick derecho |
| Bomba: un toque la tira, mantener apunta, Vista cancela | X | Cruceta abajo |
| Bengalas | T | Pulsar el joystick izquierdo |
| Vista | C | Y |
| Pausa | Esc o P | Menú |

## Pruebas y herramientas

| | Comando |
| --- | --- |
| Pruebas sin Unity ([SDK de .NET 10](https://dotnet.microsoft.com/download)) | `dotnet test -c Release tools/dotnet/Tests` |
| Las mismas pruebas y seis más, en Unity | **Window > General > Test Runner > EditMode** |
| Prestaciones del avión en cifras | `dotnet run -c Release --project tools/dotnet/FlightTest` |
| Buscar recursos que faltan o están mal colocados | **Black Horizon > Check Project** |
| Vista previa para el navegador, y un programa que la juega con toques | [`preview/README.md`](preview/README.md) |
| Volver a generar modelos y texturas, las caras y los vídeos de la historia | [`tools/art/README.md`](tools/art/README.md) |
| Volver a grabar la voz de una frase cambiada | El principio de [`tools/audio/voices.py`](tools/audio/voices.py) |

## Dónde está cada cosa

| Carpeta | Contenido |
| --- | --- |
| `Assets/BlackHorizon/Scripts` | El juego sin Unity: vuelo, controles, pantallas, combate, historia, mundo, sesión, partidas guardadas |
| `Assets/BlackHorizon/Game` | La parte de Unity: dibujo, entrada, sonido, menús, páginas de la historia, configuración y compilación |
| `Assets/BlackHorizon/Shaders` | Shaders. `Library` se comparte con la vista previa |
| `Assets/BlackHorizon/Data` | Datos de vuelo, articulaciones del modelo, números del combate, textos en los dos idiomas; `Story` es el guion |
| `Assets/BlackHorizon/Art`, `Audio` | Modelos, texturas, tipografías, caras, vídeos, sonidos y voces, con sus licencias |
| `Assets/BlackHorizon/Tests` | Pruebas |
| `preview` | La vista previa para el navegador |
| `tools` | Generadores de datos, arte, sonidos y voces; programas de prueba |

## Documentos

- [Diseño del juego](docs/GAME_DESIGN_DOCUMENT.md)
- [Biblia narrativa](docs/NARRATIVE_BIBLE.md): quién es quién y qué pasa, con todos los finales
- [El lenguaje del guion](docs/STORY_LANGUAGE.md): cómo se escriben escenas, decisiones y vuelos
- [Especificaciones de los aviones](docs/AIRCRAFT_SPECIFICATIONS.md)
- [Arquitectura técnica](docs/TECHNICAL_ARCHITECTURE.md)
- [Hoja de ruta](docs/DEVELOPMENT_ROADMAP.md)
- [Recursos necesarios](docs/ASSET_REQUIREMENTS.md): cómo sustituir un modelo, una textura o un sonido
- [Informe del hito 1](docs/MILESTONE_1_REPORT.md)

## Si algo falla

| Lo que ves | Qué hacer |
| --- | --- |
| Errores tras la primera apertura | Elige **Black Horizon > Set Up Project**. Solo rellena lo que está vacío y después enumera lo que sigue mal |
| No se pueden resolver los paquetes | Unity necesita conexión a internet la primera vez |
| «This Unity has no iOS Build Support» | Unity Hub > Installs > el engranaje junto a 6000.3.31f1 > Add modules |
| Xcode: «Failed to register bundle identifier» o falta un perfil | Usa un identificador propio; mira [más arriba](#instalarlo-en-un-iphone) |
| La inclinación no hace nada | Necesita un sensor de movimiento, así que funciona en el teléfono y no en el editor |
| La imagen va a tirones o el teléfono se calienta | Ajustes > Imagen: Baja o Media. Ajustes > Fotogramas por segundo: 30 |

## Licencias

- **Los archivos de terceros** están en [`Art/LICENSES.md`](Assets/BlackHorizon/Art/LICENSES.md): tipografías con la SIL Open Font License y texturas del
  terreno a partir de escaneos de Poly Haven, con CC0. Ahí está también de dónde salen las voces y las personas de la historia.
- **El código y los demás recursos** se hicieron para este proyecto. Todavía no se ha elegido una licencia, así que otras personas pueden
  verlos aquí, pero no usarlos.
- Los datos de vuelo parten de un informe de la NASA de dominio público. El avión es ficticio, y esto es un juego, no una herramienta de
  ingeniería ni de entrenamiento.
