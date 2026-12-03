using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BibliotecaVR
{
    public class LibraryUIController : MonoBehaviour
    {
        [Header("API")]
        [SerializeField] private LibraryApiClient api;

        [Header("Ventana")]
        [SerializeField] private Button botonCerrar;

        [Header("Paneles")]
        [SerializeField] private GameObject panelCategorias;
        [SerializeField] private GameObject panelLibros;
        [SerializeField] private GameObject panelLectura;

        [Header("Categorías")]
        [SerializeField] private RectTransform categoriasContent;
        [SerializeField] private ScrollRect categoriasScroll;
        [SerializeField] private TextMeshProUGUI categoriasEstado;

        [Header("Libros")]
        [SerializeField] private RectTransform librosContent;
        [SerializeField] private ScrollRect librosScroll;
        [SerializeField] private TextMeshProUGUI librosEstado;
        [SerializeField] private TextMeshProUGUI librosTitulo;
        [SerializeField] private Button botonVolverCategorias;

        [Header("Lectura")]
        [SerializeField] private TextMeshProUGUI lecturaTitulo;
        [SerializeField] private TextMeshProUGUI lecturaAutor;
        [SerializeField] private TextMeshProUGUI lecturaTexto;
        [SerializeField] private ScrollRect lecturaScroll;
        [SerializeField] private TextMeshProUGUI paginaIndicador;
        [SerializeField] private Button botonAnterior;
        [SerializeField] private Button botonSiguiente;
        [SerializeField] private Button botonVolverLibros;

        [Header("Estilo de botones dinámicos")]
        [SerializeField] private TMP_FontAsset fontAsset;
        [SerializeField] private Color buttonColor = new Color(0.12f, 0.25f, 0.42f, 1f);
        [SerializeField] private Color buttonHoverColor = new Color(0.20f, 0.40f, 0.62f, 1f);
        [SerializeField] private Color buttonPressedColor = new Color(0.08f, 0.18f, 0.32f, 1f);
        [SerializeField] private Color buttonTextColor = new Color(0.95f, 0.97f, 1f, 1f);

        private readonly List<GameObject> categoriasItems = new List<GameObject>();
        private readonly List<GameObject> librosItems = new List<GameObject>();

        private int categoriaSeleccionadaId = -1;
        private string categoriaSeleccionadaNombre = string.Empty;
        private LibroDto libroSeleccionado;
        private LibroContenidoDto contenidoActual;
        private int paginaActual;
        private bool listenersReady;

        public void Configure(
            LibraryApiClient apiClient,
            Button cerrarButton,
            GameObject categoriasPanel,
            GameObject librosPanel,
            GameObject lecturaPanel,
            RectTransform categoriasContentTransform,
            ScrollRect categoriasScrollRect,
            TextMeshProUGUI categoriasStatusText,
            RectTransform librosContentTransform,
            ScrollRect librosScrollRect,
            TextMeshProUGUI librosStatusText,
            TextMeshProUGUI librosTitleText,
            Button volverCategoriasButton,
            TextMeshProUGUI lecturaTitleText,
            TextMeshProUGUI lecturaAuthorText,
            TextMeshProUGUI lecturaBodyText,
            ScrollRect lecturaScrollRect,
            TextMeshProUGUI paginaIndicatorText,
            Button anteriorButton,
            Button siguienteButton,
            Button volverLibrosButton,
            TMP_FontAsset buttonFont)
        {
            api = apiClient;
            botonCerrar = cerrarButton;
            panelCategorias = categoriasPanel;
            panelLibros = librosPanel;
            panelLectura = lecturaPanel;

            categoriasContent = categoriasContentTransform;
            categoriasScroll = categoriasScrollRect;
            categoriasEstado = categoriasStatusText;

            librosContent = librosContentTransform;
            librosScroll = librosScrollRect;
            librosEstado = librosStatusText;
            librosTitulo = librosTitleText;
            botonVolverCategorias = volverCategoriasButton;

            lecturaTitulo = lecturaTitleText;
            lecturaAutor = lecturaAuthorText;
            lecturaTexto = lecturaBodyText;
            lecturaScroll = lecturaScrollRect;
            paginaIndicador = paginaIndicatorText;
            botonAnterior = anteriorButton;
            botonSiguiente = siguienteButton;
            botonVolverLibros = volverLibrosButton;

            fontAsset = buttonFont;
            WireListeners();
            PrepararTextoLectura();
        }

        private void Awake()
        {
            if (api == null)
                api = GetComponent<LibraryApiClient>();

            WireListeners();
            PrepararTextoLectura();
        }

        /// <summary>
        /// El texto de las páginas llega en HTML y se convierte a etiquetas de TMP
        /// con HtmlToTmpConverter. Para que esas etiquetas se interpreten, el
        /// componente de lectura debe tener Rich Text activado.
        /// </summary>
        private void PrepararTextoLectura()
        {
            if (lecturaTexto == null)
                return;

            if (!lecturaTexto.richText)
                lecturaTexto.richText = true;

            lecturaTexto.overflowMode = TextOverflowModes.Overflow;
        }

        private void OnEnable()
        {
            // Cada vez que la ventana flotante se abre (SetActive(true)) se
            // reinicia la navegación y se vuelven a pedir las categorías a la API.
            if (!Application.isPlaying)
                return;

            ShowCategorias();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
        }

        private void WireListeners()
        {
            if (listenersReady)
                return;

            if (botonCerrar != null)
                botonCerrar.onClick.AddListener(CerrarVentana);
            if (botonVolverCategorias != null)
                botonVolverCategorias.onClick.AddListener(ShowCategorias);
            if (botonVolverLibros != null)
                botonVolverLibros.onClick.AddListener(ShowLibros);
            if (botonAnterior != null)
                botonAnterior.onClick.AddListener(AnteriorPagina);
            if (botonSiguiente != null)
                botonSiguiente.onClick.AddListener(SiguientePagina);

            listenersReady = true;
        }

        public void CerrarVentana()
        {
            gameObject.SetActive(false);
        }

        public void ShowCategorias()
        {
            StopAllCoroutines();

            SetPanel(panelCategorias, true);
            SetPanel(panelLibros, false);
            SetPanel(panelLectura, false);

            categoriaSeleccionadaId = -1;
            categoriaSeleccionadaNombre = string.Empty;
            libroSeleccionado = null;
            contenidoActual = null;
            paginaActual = 0;

            limpiar(categoriasItems, categoriasContent);
            limpiar(librosItems, librosContent);

            if (categoriasEstado != null)
                categoriasEstado.text = "Cargando categorías...";
            if (librosEstado != null)
                librosEstado.text = "Cargando libros...";
            if (lecturaTexto != null)
                lecturaTexto.text = string.Empty;
            if (paginaIndicador != null)
                paginaIndicador.text = string.Empty;

            ResetScroll(categoriasScroll);

            if (isActiveAndEnabled && api != null)
                StartCoroutine(CargarCategorias());
        }

        public void ShowLibros()
        {
            if (categoriaSeleccionadaId < 0)
            {
                ShowCategorias();
                return;
            }

            StopAllCoroutines();

            SetPanel(panelCategorias, false);
            SetPanel(panelLibros, true);
            SetPanel(panelLectura, false);

            if (librosTitulo != null)
                librosTitulo.text = categoriaSeleccionadaNombre;

            limpiar(librosItems, librosContent);
            if (librosEstado != null)
                librosEstado.text = "Cargando libros...";

            ResetScroll(librosScroll);

            if (isActiveAndEnabled && api != null)
                StartCoroutine(CargarLibros(categoriaSeleccionadaId));
        }

        private IEnumerator CargarCategorias()
        {
            yield return api.GetCategorias(
                categorias =>
                {
                    limpiar(categoriasItems, categoriasContent);

                    if (categorias.Count == 0)
                    {
                        if (categoriasEstado != null)
                            categoriasEstado.text = "No hay categorías disponibles.";
                        return;
                    }

                    if (categoriasEstado != null)
                        categoriasEstado.text = categorias.Count + " categorías disponibles";

                    foreach (var categoria in categorias)
                    {
                        var categoriaLocal = categoria;
                        var boton = CrearBoton(
                            categoriasContent,
                            categoriaLocal.nombre,
                            null,
                            76f,
                            30f,
                            () => SeleccionarCategoria(categoriaLocal));

                        categoriasItems.Add(boton.gameObject);
                    }

                    ResetScroll(categoriasScroll);
                },
                error =>
                {
                    if (categoriasEstado != null)
                        categoriasEstado.text = error;
                });
        }

        private IEnumerator CargarLibros(int categoriaId)
        {
            yield return api.GetLibros(
                categoriaId,
                libros =>
                {
                    limpiar(librosItems, librosContent);

                    if (libros.Count == 0)
                    {
                        if (librosEstado != null)
                            librosEstado.text = "Esta categoría no tiene libros.";
                        return;
                    }

                    if (librosEstado != null)
                        librosEstado.text = libros.Count + " libros disponibles";

                    foreach (var libro in libros)
                    {
                        var libroLocal = libro;
                        var detalle = string.IsNullOrWhiteSpace(libroLocal.descripcion)
                            ? string.Empty
                            : libroLocal.descripcion;
                        var subtitulo = libroLocal.autor + " (" + libroLocal.anio + ")";
                        if (!string.IsNullOrEmpty(detalle))
                            subtitulo += "\n" + detalle;

                        var boton = CrearBoton(
                            librosContent,
                            libroLocal.titulo,
                            subtitulo,
                            152f,
                            29f,
                            () => SeleccionarLibro(libroLocal));

                        librosItems.Add(boton.gameObject);
                    }

                    ResetScroll(librosScroll);
                },
                error =>
                {
                    if (librosEstado != null)
                        librosEstado.text = error;
                });
        }

        private void SeleccionarCategoria(CategoriaDto categoria)
        {
            categoriaSeleccionadaId = categoria.id;
            categoriaSeleccionadaNombre = categoria.nombre;
            ShowLibros();
        }

        private void SeleccionarLibro(LibroDto libro)
        {
            libroSeleccionado = libro;
            SetPanel(panelCategorias, false);
            SetPanel(panelLibros, false);
            SetPanel(panelLectura, true);

            if (lecturaTitulo != null)
                lecturaTitulo.text = libro.titulo;

            if (lecturaAutor != null)
                lecturaAutor.text = libro.autor;

            if (lecturaTexto != null)
                lecturaTexto.text = "Cargando contenido...";

            if (paginaIndicador != null)
                paginaIndicador.text = string.Empty;

            botonAnterior.interactable = false;
            botonSiguiente.interactable = false;

            ResetScroll(lecturaScroll);

            if (isActiveAndEnabled && api != null)
                StartCoroutine(CargarContenido(libro.id));
        }

        private IEnumerator CargarContenido(int libroId)
        {
            yield return api.GetContenido(
                libroId,
                contenido =>
                {
                    contenidoActual = contenido;
                    paginaActual = 0;

                    if (contenido.paginas == null || contenido.paginas.Count == 0)
                    {
                        if (lecturaTexto != null)
                            lecturaTexto.text = "Este libro no tiene páginas para mostrar.";
                        if (paginaIndicador != null)
                            paginaIndicador.text = "Sin páginas";
                        botonAnterior.interactable = false;
                        botonSiguiente.interactable = false;
                        return;
                    }

                    if (lecturaTitulo != null && !string.IsNullOrWhiteSpace(contenido.titulo))
                        lecturaTitulo.text = contenido.titulo;

                    if (lecturaAutor != null && !string.IsNullOrWhiteSpace(contenido.autor))
                        lecturaAutor.text = contenido.autor;

                    MostrarPagina();
                },
                error =>
                {
                    if (lecturaTexto != null)
                        lecturaTexto.text = error;
                    if (paginaIndicador != null)
                        paginaIndicador.text = "Error";
                    botonAnterior.interactable = false;
                    botonSiguiente.interactable = false;
                });
        }

        private void AnteriorPagina()
        {
            if (contenidoActual == null || paginaActual <= 0)
                return;

            paginaActual--;
            MostrarPagina();
        }

        private void SiguientePagina()
        {
            if (contenidoActual == null || contenidoActual.paginas == null)
                return;

            if (paginaActual >= contenidoActual.paginas.Count - 1)
                return;

            paginaActual++;
            MostrarPagina();
        }

        private void MostrarPagina()
        {
            if (contenidoActual == null || contenidoActual.paginas == null || contenidoActual.paginas.Count == 0)
                return;

            paginaActual = Mathf.Clamp(paginaActual, 0, contenidoActual.paginas.Count - 1);
            var pagina = contenidoActual.paginas[paginaActual];

            PrepararTextoLectura();

            if (lecturaTexto != null)
                lecturaTexto.text = pagina != null ? HtmlToTmpConverter.Convert(pagina.texto) : string.Empty;

            if (paginaIndicador != null)
                paginaIndicador.text = "Página " + (paginaActual + 1) + " / " + contenidoActual.paginas.Count;

            botonAnterior.interactable = paginaActual > 0;
            botonSiguiente.interactable = paginaActual < contenidoActual.paginas.Count - 1;

            ResetScroll(lecturaScroll);
        }

        private Button CrearBoton(
            RectTransform parent,
            string titulo,
            string subtitulo,
            float height,
            float titleSize,
            UnityAction onClick)
        {
            var go = new GameObject("Item", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.layer = 5;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.flexibleWidth = 1f;

            var image = go.GetComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var colors = button.colors;
            colors.normalColor = buttonColor;
            colors.highlightedColor = buttonHoverColor;
            colors.pressedColor = buttonPressedColor;
            colors.selectedColor = buttonHoverColor;
            colors.disabledColor = new Color(0.15f, 0.17f, 0.20f, 0.7f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            var textGo = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.layer = 5;
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(22f, 10f);
            textRect.offsetMax = new Vector2(-22f, -10f);

            var title = textGo.GetComponent<TextMeshProUGUI>();
            title.font = fontAsset;
            title.text = titulo;
            title.fontSize = titleSize;
            title.color = buttonTextColor;
            title.alignment = TextAlignmentOptions.Left;
            title.textWrappingMode = TextWrappingModes.Normal;
            title.overflowMode = TextOverflowModes.Truncate;
            title.richText = false;
            title.raycastTarget = false;

            if (!string.IsNullOrEmpty(subtitulo))
            {
                var subGo = new GameObject("Detalle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                subGo.layer = 5;
                var subRect = subGo.GetComponent<RectTransform>();
                subRect.SetParent(rect, false);
                subRect.anchorMin = Vector2.zero;
                subRect.anchorMax = Vector2.one;
                subRect.offsetMin = new Vector2(22f, 10f);
                subRect.offsetMax = new Vector2(-22f, -10f);

                var detail = subGo.GetComponent<TextMeshProUGUI>();
                detail.font = fontAsset;
                detail.text = subtitulo;
                detail.fontSize = titleSize * 0.68f;
                detail.color = new Color(0.78f, 0.84f, 0.92f, 1f);
                detail.alignment = TextAlignmentOptions.BottomLeft;
                detail.textWrappingMode = TextWrappingModes.Normal;
                detail.overflowMode = TextOverflowModes.Truncate;
                detail.richText = false;
                detail.raycastTarget = false;

                var titleLayout = textGo.AddComponent<LayoutElement>();
                titleLayout.preferredHeight = height * 0.52f;
                textRect.anchorMin = new Vector2(0f, 0.42f);
            }

            return button;
        }

        private static void SetPanel(GameObject panel, bool active)
        {
            if (panel != null)
                panel.SetActive(active);
        }

        private static void limpiar(List<GameObject> items, RectTransform content)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                    Destroy(items[i]);
            }

            items.Clear();

            if (content == null)
                return;

            for (var i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);
        }

        private static void ResetScroll(ScrollRect scroll)
        {
            if (scroll == null)
                return;

            Canvas.ForceUpdateCanvases();
            if (scroll.content != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
