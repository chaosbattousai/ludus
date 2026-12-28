# Ludus

**Less browsing. More playing.** Menos buscar, más jugar.

[English](README.md)

Una barra delgada para tu segundo monitor, con un cajón donde están todos tus juegos instalados, vengan de la tienda que vengan. Un clic abre el cajón y otro inicia el juego.

![La barra, con temperaturas, uso, FPS y reloj, y debajo el juego en curso](docs/images/playing.es.png)

<img src="docs/images/drawer.es.png" alt="El cajón, con los filtros por etiqueta y las portadas de los juegos instalados en tres columnas" width="420"> <img src="docs/images/random.es.png" alt="Un juego al azar, con sus horas, sus etiquetas y los botones Jugar y Otro" width="420">

<img src="docs/images/week.es.png" alt="Tu semana: el tiempo de cada día y los juegos más jugados" width="844">

> **Versión alpha.** Se hizo para una sola computadora y ahora se comparte. Ahí funciona a diario, pero no se ha probado en muchas otras.

## Qué hace

- Encuentra solo los juegos de **Steam, Xbox, EA y Ubisoft Connect**, en todos los discos.
- Encuentra los juegos de **tus propias carpetas**: cada subcarpeta es un juego y Ludus elige su programa.
- Toma las portadas de Steam para los juegos de todas las tiendas, así todas se ven iguales. También puedes usar tu propia imagen o pegar un enlace.
- Pone a cada juego sus **etiquetas**, como acción o carreras, y filtra por ellas.
- Sabe las **horas** de cada juego: Steam dice las de los suyos y Ludus cuenta las demás mientras está abierto.
- Muestra **tu semana**: el tiempo de cada día y los juegos que más jugaste.
- Busca mientras escribes, deja tus **favoritos** primero y ordena los demás por última sesión, nombre u horas.
- Ofrece un **juego al azar** cuando no sabes qué jugar.
- Muestra en la barra el **uso de CPU, GPU y RAM, las temperaturas y los FPS**.
- Cierra la ventana que EA y Ubisoft Connect ponen en pantalla al terminar un juego.
- Guarda los juegos para adultos detrás de un PIN.
- Está en **español e inglés**, y puedes [agregar tu idioma](TRANSLATING.md) (guía en inglés).
- Ocupa espacio real en el monitor, como la barra de tareas: las ventanas maximizadas no la tapan.

No tiene cuentas, anuncios ni telemetría, y nunca pide permisos de administrador.

## Qué necesitas

Solo Windows es obligatorio. Lo demás depende de lo que quieras usar.

| Para | Necesitas |
| --- | --- |
| Ludus | Windows de 64 bits. Probado en Windows 11. No hace falta instalar .NET |
| La barra | Cualquier monitor. Si tienes dos, va al secundario, y puedes cambiarlo en **Ajustes**, **General** |
| Juegos de una tienda | Esa tienda instalada y con tu cuenta iniciada: Ludus le pide que abra el juego |
| Juegos sin tienda | Una carpeta que cumpla [estas reglas](#carpetas-y-nombres) |
| Portadas | Internet, solo la primera vez para cada juego |
| Etiquetas | Internet, una vez al mes para cada juego |
| Uso de CPU y RAM | Nada |
| Uso y temperatura de la GPU | Una tarjeta gráfica AMD con su controlador |
| Temperatura del CPU | Un procesador AMD Ryzen y [HWiNFO](https://www.hwinfo.com) (64 bits) abierto |
| FPS | [RivaTuner Statistics Server](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) abierto. Si tienes MSI Afterburner, seguramente ya lo tienes |

HWiNFO y RivaTuner son programas gratuitos de otros autores. Ludus no los incluye, no los instala y no los abre. [Cómo configurarlos](#indicadores).

## Instalar

1. Descarga el zip de [Releases](../../releases) y descomprímelo donde quieras tenerlo.
2. Abre `Ludus.exe`. Los juegos de tus tiendas aparecen solos.
3. Si tienes juegos sin tienda, agrega su carpeta: clic derecho en la barra, **Ajustes**, **Carpetas**, **Agregar**.
4. Para tener la barra cada vez que enciendes la computadora, haz que [inicie con Windows](#iniciar-con-windows).
5. Para las temperaturas y los FPS, configura [HWiNFO y RivaTuner](#indicadores).

Windows puede avisar que no conoce el programa, porque no está firmado. Elige **Más información** y luego **Ejecutar de todas formas**. Si prefieres, [compílalo tú](#compilar).

## Usar

| Para | Haz esto |
| --- | --- |
| Abrir o cerrar el cajón | Clic en el control. También lo cierran Escape y un clic fuera |
| Iniciar un juego | Clic en su portada |
| Tener un juego siempre arriba | Clic derecho en su portada: **Agregar a favoritos**. Con favoritos, el cajón tiene un filtro para ellos |
| Ver solo un tipo de juego | Las etiquetas bajo el buscador. Con varias, solo los juegos que las tienen todas |
| Cambiar las etiquetas de un juego | Clic derecho en su portada: **Etiquetas**. Lo que cambies se conserva, diga lo que diga Steam |
| Cambiar las etiquetas que hay | **Ajustes**, **Etiquetas**: sus nombres y las etiquetas de Steam que alimentan cada una |
| Cambiar el orden | El botón junto al buscador: **Última sesión**, **Nombre** u **Horas jugadas** |
| Ver las horas y la última sesión de un juego | Mira la esquina de su portada |
| Ver qué jugaste esta semana | Las barras junto al buscador. Las flechas van a otras semanas |
| Corregir lo que jugaste | **Ajustes**, **Partidas**: agrega, cambia o elimina una partida |
| No saber qué jugar | El dado junto al buscador: un juego al azar entre los que se ven |
| Ocultar, marcar como NSFW o editar un juego | Clic derecho en su portada: **Ocultar**, **Marcar NSFW**, **Editar** |
| Abrir los ajustes, ver la versión o salir | Clic derecho en la barra: **Ajustes**, **Acerca de**, **Cerrar** |
| Agregar una carpeta con juegos | **Ajustes**, **Carpetas**, **Agregar** |
| Cambiar el monitor o las columnas | **Ajustes**, **General** |
| Cambiar el idioma | **Ajustes**, **General**, **Idioma**, **Guardar**. Si no eliges, usa el de Windows |
| Cambiar los colores | **Ajustes**, **General**, **Tema**, **Guardar**. Si no eliges, usa el de Windows |
| Hacer que inicie con Windows | **Ajustes**, **General**, **Iniciar con Windows**, **Guardar** |

Los juegos nuevos y los borrados se detectan al iniciar la barra y cada vez que abres el cajón.

**Jugando ahora** muestra el juego y el tiempo de sesión debajo de la barra. Usa la flecha para integrarlos en la barra o volver a desplegar el banner. Ludus recuerda tu elección. Al abrir el cajón, la partida se oculta temporalmente.

Al terminar el juego, la barra muestra durante 15 segundos cuánto jugaste y tu total de la semana. Cambia el tiempo en **Ajustes**, **General**, **Segundos del resumen**; con 0 se apaga.

Ludus anota cada partida de un minuto o más, de los juegos que reconoce mientras está abierto. Las partidas anteriores no se conocen, tampoco las de Steam. Los juegos que se abren con el mismo programa, como un emulador, tienen horas pero no partidas. Los juegos ocultos tampoco tienen partidas. En un juego de Steam, cambiar una partida cambia tu semana, no sus horas totales.

Ludus comprueba los juegos cada 15 segundos. El cronómetro empieza cuando reconoce el juego, aunque lo hayas abierto desde otra aplicación, y vuelve a cero si reinicias Ludus. Las horas totales vienen de la biblioteca. Los juegos privados, ocultos o pendientes de clasificación quedan fuera de la barra. Si Windows oculta la ruta del programa, es posible que Ludus no pueda identificarlo.

**¿Abre el programa equivocado?** Clic derecho en la portada, **Editar**, y elige otro en **Programa o dirección**. Vacío vuelve al automático. Si siempre elige un instalador o una utilidad, agrega parte de su nombre en **Exclusiones**.

**¿Una tienda instaló un juego en una de tus carpetas?** La carpeta sigue siendo tuya y el juego aparece junto a los demás. Si la tienda detectó la carpeta primero, agrégala a mano en **Carpetas**.

### Iniciar con Windows

Está apagado hasta que lo actives:

1. Pon `Ludus.exe` en la carpeta donde se va a quedar y ábrelo desde ahí.
2. Clic derecho en la barra, **Ajustes**, **General**.
3. Marca **Iniciar con Windows** y pulsa **Guardar**.

Si después mueves el programa, ábrelo una vez desde su nueva carpeta. Si aun así no inicia, busca Ludus en las **Aplicaciones de arranque** del Administrador de tareas: puede estar deshabilitado ahí.

Para tener temperaturas y FPS desde el inicio, haz que HWiNFO y RivaTuner también inicien con Windows, cada uno en su propia configuración.

## Carpetas y nombres

### Juegos de una tienda

No hay que nombrar ni configurar nada. Ludus pregunta a Windows o a la tienda dónde están los juegos, en todos los discos.

| Tienda | Dónde busca | Qué debe tener cada juego |
| --- | --- | --- |
| Steam | Todas las bibliotecas que Steam conoce, como `D:\SteamLibrary` | Su `appmanifest_*.acf` en `steamapps` |
| Xbox | La carpeta de juegos de cada disco, normalmente `D:\XboxGames` | `Content\appxmanifest.xml` |
| EA | Las carpetas de los juegos que Windows tiene como instalados, como `D:\EA Games` | `__Installer\installerdata.xml` |
| Ubisoft Connect | Las carpetas que Ubisoft Connect anotó en Windows, como `D:\Ubisoft Games` | `uplay_install.manifest` |

Esos archivos los crean las tiendas. Ten en cuenta dos cosas:

- Instala los juegos de EA y de Ubisoft dentro de una carpeta, `D:\EA Games\Mi Juego`, y no en la raíz del disco, `D:\Mi Juego`.
- Si una carpeta de tienda no se detecta y la agregas a mano, debe llamarse `XboxGames`, `EA Games` o `Ubisoft Games`. La de Steam debe contener `steamapps`. Con otro nombre se lee como una carpeta tuya.

### Tus propias carpetas

Para los juegos sin tienda. Crea una carpeta para todos, con **una subcarpeta por juego**, y agrega la grande en **Ajustes**, **Carpetas**, **Agregar**.

```
D:\Juegos                    <- agrega esta
├── Hollow Knight            <- un juego: así se llamará en el cajón
│   ├── hollow_knight.exe
│   └── ...
└── Stardew Valley
    ├── Stardew Valley.exe
    └── ...
```

- **Llama a la subcarpeta como el juego en Steam, en inglés.** Ese nombre se ve en el cajón y sirve para buscar la portada. No importan las mayúsculas, las tildes ni los símbolos. Basta el comienzo del nombre, pero lo que sobra estorba:

  | Carpeta | Portada |
  | --- | --- |
  | `Hollow Knight` | La encuentra |
  | `hollow knight` | La encuentra |
  | `Hollow Knight v1.5` | No la encuentra |
  | `Hollow Knight [GOG]` | No la encuentra |
  | `HK` | No la encuentra, o pone la de otro juego |

- La subcarpeta debe tener el juego ya instalado o descomprimido, con su `.exe` a cualquier profundidad. Ludus elige el más grande que no sea un instalador ni una utilidad.
- No agrupes los juegos en más niveles. En `D:\Juegos\RPG\Mi Juego`, `RPG` se tomaría por un juego. Agrega `D:\Juegos\RPG` en vez de `D:\Juegos`.
- Un `.exe` suelto en `D:\Juegos`, sin su propia subcarpeta, no se ve.
- Puedes agregar varias carpetas, en varios discos, pero no un disco entero ni una carpeta dentro de otra. No repitas el nombre de un juego entre ellas.
- Mover un juego a otra de tus carpetas conserva sus ajustes. Cambiar el nombre de su subcarpeta lo vuelve un juego nuevo.
- Las carpetas ocultas se ignoran.

**¿No puedes cambiar el nombre de la carpeta?** Clic derecho en la portada, **Editar**, y cambia **Nombre**, o elige tú la portada: una imagen JPG o PNG, o un enlace a una. Las verticales de 600 × 900 encajan exactas.

**¿Un solo juego, o uno de Epic, GOG o Battle.net?** Agrégalo en **Ajustes**, **Juegos**, **Agregar**, con su programa o con la dirección que lo abre.

## Indicadores

Lo que no está disponible no se muestra, y cada indicador se puede apagar o mover en **Ajustes**, **Indicadores**.

### Temperatura del CPU, con HWiNFO

Windows solo da esta temperatura a programas con permisos de administrador, así que Ludus la lee de HWiNFO.

1. Instala [HWiNFO](https://www.hwinfo.com), el de 64 bits, y ábrelo en modo **Sensors-only**.
2. En la ventana de sensores, abre la configuración y ve a la pestaña **HWiNFO Gadget**.
3. Activa **Enable reporting to Gadget**.
4. En la lista, selecciona **CPU (Tctl/Tdie)** y activa **Report value in Gadget**.
5. Deja HWiNFO abierto. Puede estar minimizado, y en su configuración puedes hacer que inicie con Windows.

La temperatura aparece en unos segundos. El nombre debe ser exactamente `CPU (Tctl/Tdie)`, que es el de los procesadores AMD Ryzen.

### FPS, con RivaTuner

1. Instala [RivaTuner Statistics Server](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) y déjalo abierto. Puede iniciar con Windows.
2. Deja **Application detection level** en *Low* o más. Con *None* no mide nada.
3. Si no quieres su texto sobre el juego, pon **Show On-Screen Display** en *Off*. Ludus igual recibe los FPS.

Los FPS solo se ven mientras juegas algo que está en el cajón. Abre RivaTuner antes que el juego. Algunos juegos con antitrampas no lo dejan medir.

### ¿Falta algo?

| Falta | Revisa |
| --- | --- |
| Temperatura del CPU | HWiNFO está abierto, el reporte está activado y el sensor es `CPU (Tctl/Tdie)` |
| FPS | RivaTuner estaba abierto antes que el juego, y el juego está en el cajón |
| GPU | La tarjeta es AMD y su controlador está instalado |
| Todos los indicadores | Están activados en **Ajustes**, **Indicadores** |

## Tus datos

Todo está en `%LOCALAPPDATA%\Ludus`: la base de datos, las portadas y el registro de errores. Las carpetas de tus juegos solo se leen.

Ludus se conecta a internet para tres cosas: envía los nombres de tus juegos, o sus números en Steam, a los servicios públicos de Steam para encontrar sus portadas y sus etiquetas; abre los enlaces que pegas como portada; y pregunta a GitHub, al iniciar y una vez al día, si hay una versión nueva. No envía a GitHub nada sobre ti ni sobre tus juegos, y nunca descarga la versión nueva: un punto en la barra te avisa y el menú de la barra abre su página. Se apaga en **Ajustes**, **General**, **Avisar de versiones nuevas**.

El PIN evita miradas curiosas, no a alguien decidido: los juegos siguen visibles en sus tiendas y carpetas. Si lo olvidas, `Ludus.exe --reset-pin` lo borra, y los juegos marcados siguen ocultos hasta que crees uno nuevo.

**Para desinstalar:** apaga **Iniciar con Windows** en **Ajustes**, **General**, cierra la barra y borra el programa y `%LOCALAPPDATA%\Ludus`.

## Límites conocidos

- No hay datos de GPU para NVIDIA ni Intel, ni temperatura del CPU para Intel.
- Epic, GOG y Battle.net no se detectan. Sus juegos se pueden agregar como carpeta o uno por uno.
- No se cuentan las horas de un juego agregado con una dirección, un acceso directo o el programa de una tienda. Uno agregado con un navegador o un emulador cuenta todo el tiempo que ese programa esté abierto.
- Al terminar un juego de EA o de Ubisoft, puede cerrarse una vez la ventana de la tienda que tú abras en los 30 segundos siguientes. Se apaga en **Ajustes**, **General**, **Cerrar la tienda al salir**.
- Si creas una biblioteca de Steam en una de tus carpetas, la carpeta pasa a Steam y tus otros juegos de ahí salen del cajón.

## Compilar

Necesita el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) en Windows.

```
dotnet test
dotnet publish src/Ludus.App -c Release --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

| Proyecto | Contiene |
| --- | --- |
| `src/Ludus.Domain` | Las reglas, sin Windows, base de datos ni pantallas |
| `src/Ludus.Data` | SQLite, el buscador de cada tienda, los sensores y la búsqueda en Steam |
| `src/Ludus.App` | Las ventanas WPF y sus controladores |
| `tests/Ludus.Tests` | Pruebas con xUnit |

Para traducir Ludus, mira [TRANSLATING.md](TRANSLATING.md) (en inglés).

Para agregar otra tienda, implementa `IGameScanner` en `Ludus.Data`, agrega su plataforma en una migración nueva y registra el buscador en `App.xaml.cs`.

## Contacto

Cuenta un problema o una idea en [Issues](../../issues), o escribe a kagebattousai@outlook.com. Si algo falló, ayuda `%LOCALAPPDATA%\Ludus\app.log`; puede contener los nombres de tus carpetas.

## Créditos

Hecho en Ecuador 🇪🇨 por [chaosbattousai](https://github.com/chaosbattousai), con Claude, de Anthropic, como coautor.

[Licencia MIT](LICENSE). Los iconos y las librerías de otros están en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Las portadas y los nombres de los juegos y las tiendas pertenecen a sus dueños, que no tienen relación con este proyecto.
