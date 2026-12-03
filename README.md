# 📚 Biblioteca Virtual Interactiva (Unity VR / PC)

Una experiencia de **biblioteca virtual 3D** construida en Unity donde puedes explorar libremente un edificio detallado, sumergirte en una atmósfera sonora envolvente y leer libros reales directamente dentro del entorno virtual.

Lo que hace único a este proyecto es que **todo el catálogo es 100% dinámico en tiempo real**: los libros no están pregrabados en el juego, sino que se alimentan directamente desde una API web en producción administrada desde un panel externo.

El código del panel de administrador se encuentra en este [repositorio](https://github.com/IanDiaz05/bibliotecaunity-webapp).

---
## Características Principales

* **Exploración Libre e Inmersiva:** Recorre las instalaciones, salas y estanterías de una biblioteca virtual diseñada en 3D.
* **Atmósfera Sonora:** Sonidos ambientales integrados que recrean la calma y espacialidad de una biblioteca real mientras caminas por el recinto.
* **Catálogo 100% Dinámico en Tiempo Real:** Cualquier libro, categoría o página nueva que se agregue, edite o elimine desde el panel web administrativo aparece al instante dentro del entorno virtual sin necesidad de recompilar ni reiniciar la aplicación.
* **Interfaz Espacial Flotante:** Al interactuar con la terminal principal del escritorio, se despliega una ventana holográfica flotante en el espacio 3D desde donde puedes:
  1. Explorar las **categorías** disponibles.
  2. Consultar los **libros** de cada categoría junto con su autor, año y sinopsis.
  3. **Leer el contenido completo** página por página con desplazamiento fluido y controles de navegación.

---
## ¿Cómo funciona por dentro?

```mermaid
flowchart LR
    A["🖥️ Panel Web Administrador<br/>(Operaciones CRUD)"] -->|Gestiona libros y categorías| B("☁️ API REST <br/>(Endpoints Públicos)")
    B -->|Consulta datos en tiempo real| C["🥽 Entorno Virtual en Unity<br/>• Categorías dinámicas<br/>• Metadatos de libros<br/>• Lectura página por página"]
```

1. **Gestión Remota:** Desde el panel web de administración se gestionan las categorías, los libros y el texto de cada página.
2. **Conexión en Vivo:** Al abrir la interfaz de lectura dentro de Unity, el entorno consulta los endpoints públicos de la API en internet para traer siempre la información más reciente.
3. **Lectura en el Entorno:** El usuario navega por el menú espacial y lee las obras directamente dentro de la simulación.

---
## Controles

| Acción | Teclado y Mouse | Gamepad | VR (Meta Quest) |
| --- | --- | --- | --- |
| **Moverse** | `W` `A` `S` `D` / Flechas | Stick Izquierdo | Joystick Izquierdo |
| **Mirar alrededor** | Mouse | Stick Derecho | Movimiento de cabeza / Joystick Derecho |
| **Abrir / Cerrar Biblioteca** | `E` o Clic en el monitor | Botón Sur (`A` / `X`) | Gatillo apuntando al monitor |
| **Navegar y Leer** | Clic izquierdo / Rueda de scroll | Botón Sur / Stick | Rayo del control + Gatillo |

---
## Cómo ejecutar el proyecto

1. Clona este repositorio en tu equipo:
```bash
git clone https://github.com/IanDiaz05/biblioteca-unity
```

2. Abre la carpeta del proyecto desde **Unity Hub**.
3. Abre la escena principal (`Assets/Scenes/SampleScene.unity`).
4. Asegúrate de contar con conexión a internet para que el entorno pueda comunicarse con la API en producción.
5. Presiona **Play** en el editor de Unity, acércate al escritorio principal y presiona **`E`** (o haz clic sobre el monitor) para desplegar la biblioteca.

---
## Autores

* **Ian Diaz** — `230301007`
* **Gustavo Gama** — `230300791`
