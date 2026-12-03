using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BibliotecaVR.EditorTools
{
    public static class LibraryUIBuilder
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string CanvasName = "Biblioteca_Ventana";
        private const string LegacyCanvasName = "Library_Monitor_Canvas";
        private const string OverlayName = "Biblioteca_Overlay";
        private const string MonitorName = "SM_LPI_Tech_MonitorWide_01";

        private const float WindowWidth = 1.8f;
        private const float WindowHeight = 1.1f;
        private const float WindowEyeHeight = 1.5f;
        private const float WindowDistanceFromMonitor = 0.55f;
        private const float CanvasPixelWidth = 1600f;
        private const float CanvasPixelHeight = CanvasPixelWidth * WindowHeight / WindowWidth;

        private static readonly Color PanelColor = new Color(0.015f, 0.025f, 0.04f, 0.94f);
        private static readonly Color HeaderColor = new Color(0.025f, 0.055f, 0.09f, 0.98f);
        private static readonly Color ReadingColor = new Color(0.035f, 0.045f, 0.065f, 0.97f);
        private static readonly Color TextColor = new Color(0.94f, 0.97f, 1f, 1f);
        private static readonly Color MutedColor = new Color(0.72f, 0.80f, 0.90f, 1f);
        private static readonly Color AccentColor = new Color(0.45f, 0.80f, 1f, 1f);
        private static readonly Color ButtonColor = new Color(0.10f, 0.22f, 0.38f, 1f);
        private static readonly Color ButtonHoverColor = new Color(0.17f, 0.36f, 0.58f, 1f);
        private static readonly Color ButtonPressedColor = new Color(0.07f, 0.15f, 0.28f, 1f);
        private static readonly Color CloseColor = new Color(0.43f, 0.11f, 0.17f, 1f);
        private static readonly Color CloseHoverColor = new Color(0.62f, 0.18f, 0.26f, 1f);
        private static readonly Color ClosePressedColor = new Color(0.30f, 0.07f, 0.12f, 1f);

        [MenuItem("Tools/Biblioteca VR/Construir UI de lectura")]
        public static void Build()
        {
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            var font = EnsureTmpEssentials();
            if (font == null)
            {
                Debug.LogError("[LibraryUIBuilder] No se encontró la fuente por defecto de TextMeshPro.");
                return;
            }

            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
                activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var monitor = FindMonitor();
            if (monitor == null)
            {
                Debug.LogError("[LibraryUIBuilder] No se encontró el monitor " + MonitorName + " en la escena.");
                return;
            }

            var frontSign = DetermineFrontSign(monitor);
            var frontDir = monitor.TransformDirection(Vector3.forward * frontSign);
            frontDir.y = 0f;
            if (frontDir.sqrMagnitude < 0.0001f)
                frontDir = Vector3.forward * frontSign;
            frontDir.Normalize();

            DestroyIfExists(CanvasName);
            DestroyIfExists(LegacyCanvasName);
            DestroyIfExists(OverlayName);

            // --- Ventana flotante (independiente del monitor) -----------------
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.layer = 5;
            Undo.RegisterCreatedObjectUndo(canvasGo, "Crear ventana de biblioteca");

            var canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.SetParent(null, false);

            var windowPosition = new Vector3(monitor.position.x, WindowEyeHeight, monitor.position.z) +
                                 frontDir * WindowDistanceFromMonitor;
            var windowRotation = Quaternion.LookRotation(-frontDir, Vector3.up);
            canvasRect.SetPositionAndRotation(windowPosition, windowRotation);
            canvasRect.sizeDelta = new Vector2(CanvasPixelWidth, CanvasPixelHeight);

            var worldScale = WindowWidth / CanvasPixelWidth;
            canvasRect.localScale = new Vector3(worldScale, worldScale, worldScale);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = FindMainCamera();
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                              AdditionalCanvasShaderChannels.Normal |
                                              AdditionalCanvasShaderChannels.Tangent;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            scaler.dynamicPixelsPerUnit = 1f;
            scaler.referencePixelsPerUnit = 100f;

            AddRaycasters(canvasGo);
            EnsureEventSystem();

            var api = canvasGo.AddComponent<LibraryApiClient>();
            var controller = canvasGo.AddComponent<LibraryUIController>();

            var categorias = BuildCategoriasPanel(canvasRect, font, out var categoriasContent, out var categoriasScroll, out var categoriasEstado);
            var libros = BuildLibrosPanel(canvasRect, font, out var librosContent, out var librosScroll, out var librosEstado, out var librosTitulo, out var botonVolverCategorias);
            var lectura = BuildLecturaPanel(canvasRect, font, out var lecturaTitulo, out var lecturaAutor, out var lecturaTexto, out var lecturaScroll, out var paginaIndicador, out var botonAnterior, out var botonSiguiente, out var botonVolverLibros);

            var botonCerrar = BuildCloseButton(canvasRect, font);

            libros.SetActive(false);
            lectura.SetActive(false);
            categorias.SetActive(true);

            controller.Configure(
                api,
                botonCerrar,
                categorias,
                libros,
                lectura,
                categoriasContent,
                categoriasScroll,
                categoriasEstado,
                librosContent,
                librosScroll,
                librosEstado,
                librosTitulo,
                botonVolverCategorias,
                lecturaTitulo,
                lecturaAutor,
                lecturaTexto,
                lecturaScroll,
                paginaIndicador,
                botonAnterior,
                botonSiguiente,
                botonVolverLibros,
                font);

            // --- Retícula y aviso (overlay de pantalla) -----------------------
            var reticula = BuildOverlay(font, out var avisoRoot, out var avisoTexto);

            // --- Jugador: interacción con monitor y UI ------------------------
            var player = FindPlayer();
            if (player == null)
            {
                Debug.LogError("[LibraryUIBuilder] No se encontró Player_CJ ni un SimpleFPSController en la escena.");
                return;
            }

            var playerCamera = player.GetComponentInChildren<Camera>();
            var windowController = player.GetComponent<LibraryWindowController>();
            if (windowController == null)
                windowController = player.AddComponent<LibraryWindowController>();

            windowController.Configure(
                canvasGo,
                monitor,
                playerCamera,
                reticula,
                avisoRoot,
                avisoTexto,
                4f);

            // --- Monitor como interruptor ------------------------------------
            EnsureMonitorBoxCollider(monitor);

            var xrAvailable = AddXRSupport(monitor);
            var poller = monitor.GetComponent<MonitorXRSelectPoller>();
            if (poller == null)
                poller = monitor.gameObject.AddComponent<MonitorXRSelectPoller>();
            poller.Configure(windowController);

            // --- Estado inicial oculto ---------------------------------------
            canvasGo.SetActive(false);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = canvasGo;

            Debug.Log("[LibraryUIBuilder] Ventana flotante creada en " + windowPosition.ToString("F3") +
                      " (" + WindowWidth.ToString("F2") + " x " + WindowHeight.ToString("F2") + " m), orientada hacia el jugador. " +
                      "Monitor: " + GetPath(monitor) + ". XR Interaction Toolkit: " + (xrAvailable ? "detectado" : "no instalado (modo PC/Gamepad)."));
        }

        private static TMP_FontAsset EnsureTmpEssentials()
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null)
            {
                var packagePath = FindTmpEssentialsPackage();
                if (packagePath != null)
                {
#pragma warning disable CS0618
                    AssetDatabase.ImportPackage(packagePath, false);
#pragma warning restore CS0618
                    AssetDatabase.Refresh();
                }
            }

            var font = TMP_Settings.defaultFontAsset;
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            return font;
        }

        private static string FindTmpEssentialsPackage()
        {
            if (!Directory.Exists("Library/PackageCache"))
                return null;

            foreach (var root in Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*"))
            {
                var candidate = Path.Combine(root, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }

            return null;
        }

        private static void DestroyIfExists(string name)
        {
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (var transform in all)
            {
                if (transform != null && transform.name == name)
                    UnityEngine.Object.DestroyImmediate(transform.gameObject);
            }
        }

        private static Transform FindMonitor()
        {
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            Transform best = null;

            foreach (var transform in all)
            {
                if (transform == null || !transform.name.StartsWith(MonitorName, StringComparison.OrdinalIgnoreCase))
                    continue;

                var path = GetPath(transform);
                if (path.Contains("Furniture_Zone2_Books") && path.Contains("Main_Desk"))
                    return transform;

                if (best == null)
                    best = transform;
            }

            return best;
        }

        private static float DetermineFrontSign(Transform monitor)
        {
            // El teclado y el ratón están delante de la pantalla: son la pista más fiable.
            var parent = monitor.parent;
            if (parent != null)
            {
                foreach (Transform sibling in parent)
                {
                    if (sibling == monitor)
                        continue;

                    var name = sibling.name;
                    if (name.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) < 0 &&
                        name.IndexOf("Mouse", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    var local = monitor.InverseTransformPoint(sibling.position);
                    if (Mathf.Abs(local.z) > 0.05f)
                        return Mathf.Sign(local.z);
                }
            }

            var camera = FindMainCamera();
            if (camera != null)
            {
                var local = monitor.InverseTransformPoint(camera.transform.position);
                if (Mathf.Abs(local.z) > 0.05f)
                    return Mathf.Sign(local.z);
            }

            return -1f;
        }

        private static GameObject BuildCategoriasPanel(
            RectTransform canvas,
            TMP_FontAsset font,
            out RectTransform content,
            out ScrollRect scroll,
            out TextMeshProUGUI estado)
        {
            var panel = CreatePanel(canvas, "Panel_Categorias");

            var header = CreateRect("Header", panel.transform);
            Anchor(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            header.sizeDelta = new Vector2(0f, 132f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            var title = CreateText(header, "Titulo", "Biblioteca Virtual", 44f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            title.rectTransform.offsetMin = new Vector2(50f, -90f);
            title.rectTransform.offsetMax = new Vector2(-300f, -18f);

            var subtitle = CreateText(header, "Subtitulo", "Elige una categoría para explorar el catálogo", 22f, MutedColor, TextAlignmentOptions.Left, font);
            Anchor(subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f));
            subtitle.rectTransform.offsetMin = new Vector2(50f, 16f);
            subtitle.rectTransform.offsetMax = new Vector2(-300f, 54f);

            estado = CreateText(panel.transform, "Estado", "Cargando categorías...", 22f, AccentColor, TextAlignmentOptions.Left, font);
            Anchor(estado.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            estado.rectTransform.offsetMin = new Vector2(50f, -178f);
            estado.rectTransform.offsetMax = new Vector2(-50f, -142f);

            scroll = CreateScrollView(panel.transform, "ScrollView_Categorias", out content);
            Anchor(scroll.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            var scrollRect = scroll.GetComponent<RectTransform>();
            scrollRect.offsetMin = new Vector2(50f, 34f);
            scrollRect.offsetMax = new Vector2(-50f, -190f);

            return panel;
        }

        private static GameObject BuildLibrosPanel(
            RectTransform canvas,
            TMP_FontAsset font,
            out RectTransform content,
            out ScrollRect scroll,
            out TextMeshProUGUI estado,
            out TextMeshProUGUI titulo,
            out Button botonVolver)
        {
            var panel = CreatePanel(canvas, "Panel_Libros");

            var header = CreateRect("Header", panel.transform);
            Anchor(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            header.sizeDelta = new Vector2(0f, 132f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            botonVolver = CreateButton(header, "Boton_Volver", "← Volver", font, 180f, 52f);
            Anchor(botonVolver.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            botonVolver.GetComponent<RectTransform>().anchoredPosition = new Vector2(50f, 5f);

            titulo = CreateText(header, "Titulo", "Libros", 40f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(titulo.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f));
            titulo.rectTransform.offsetMin = new Vector2(258f, 20f);
            titulo.rectTransform.offsetMax = new Vector2(-300f, -20f);

            estado = CreateText(panel.transform, "Estado", "Cargando libros...", 22f, AccentColor, TextAlignmentOptions.Left, font);
            Anchor(estado.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            estado.rectTransform.offsetMin = new Vector2(50f, -178f);
            estado.rectTransform.offsetMax = new Vector2(-50f, -142f);

            scroll = CreateScrollView(panel.transform, "ScrollView_Libros", out content);
            Anchor(scroll.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            var scrollRect = scroll.GetComponent<RectTransform>();
            scrollRect.offsetMin = new Vector2(50f, 34f);
            scrollRect.offsetMax = new Vector2(-50f, -190f);

            return panel;
        }

        private static GameObject BuildLecturaPanel(
            RectTransform canvas,
            TMP_FontAsset font,
            out TextMeshProUGUI titulo,
            out TextMeshProUGUI autor,
            out TextMeshProUGUI texto,
            out ScrollRect scroll,
            out TextMeshProUGUI paginaIndicador,
            out Button botonAnterior,
            out Button botonSiguiente,
            out Button botonVolverLibros)
        {
            var panel = CreatePanel(canvas, "Panel_Lectura");

            var header = CreateRect("Header", panel.transform);
            Anchor(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            header.sizeDelta = new Vector2(0f, 132f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            titulo = CreateText(header, "Titulo", "Título del libro", 38f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(titulo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            titulo.rectTransform.offsetMin = new Vector2(50f, -80f);
            titulo.rectTransform.offsetMax = new Vector2(-300f, -18f);

            autor = CreateText(header, "Autor", "Autor", 22f, MutedColor, TextAlignmentOptions.Left, font);
            Anchor(autor.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f));
            autor.rectTransform.offsetMin = new Vector2(50f, 16f);
            autor.rectTransform.offsetMax = new Vector2(-300f, 56f);

            var readingFrame = CreateRect("Area_Lectura", panel.transform);
            Anchor(readingFrame, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            readingFrame.offsetMin = new Vector2(50f, 128f);
            readingFrame.offsetMax = new Vector2(-50f, -150f);
            AddImage(readingFrame.gameObject, ReadingColor, false);

            scroll = CreateReadingScroll(readingFrame, font, out texto);
            Anchor(scroll.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var readingRect = scroll.GetComponent<RectTransform>();
            readingRect.offsetMin = new Vector2(12f, 12f);
            readingRect.offsetMax = new Vector2(-12f, -12f);

            var bar = CreateRect("Barra_Controles", panel.transform);
            Anchor(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bar.sizeDelta = new Vector2(0f, 96f);
            bar.anchoredPosition = Vector2.zero;
            AddImage(bar.gameObject, HeaderColor, false);

            botonAnterior = CreateButton(bar, "Boton_Anterior", "← Anterior", font, 170f, 56f);
            Anchor(botonAnterior.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            botonAnterior.GetComponent<RectTransform>().anchoredPosition = new Vector2(50f, 0f);

            paginaIndicador = CreateText(bar, "Pagina", "Página 1 / 1", 26f, TextColor, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Anchor(paginaIndicador.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            paginaIndicador.rectTransform.sizeDelta = new Vector2(300f, 56f);
            paginaIndicador.rectTransform.anchoredPosition = Vector2.zero;

            botonSiguiente = CreateButton(bar, "Boton_Siguiente", "Siguiente →", font, 210f, 56f);
            Anchor(botonSiguiente.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            botonSiguiente.GetComponent<RectTransform>().anchoredPosition = new Vector2(-310f, 0f);

            botonVolverLibros = CreateButton(bar, "Boton_Volver_Libros_Inferior", "Volver a Libros", font, 240f, 56f);
            Anchor(botonVolverLibros.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            botonVolverLibros.GetComponent<RectTransform>().anchoredPosition = new Vector2(-50f, 0f);

            return panel;
        }

        private static Button BuildCloseButton(RectTransform canvas, TMP_FontAsset font)
        {
            var button = CreateButton(canvas, "Boton_Cerrar", "Cerrar [E]", font, 230f, 58f);
            var rect = button.GetComponent<RectTransform>();
            Anchor(rect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            rect.anchoredPosition = new Vector2(-24f, -24f);
            SetButtonColors(button, CloseColor, CloseHoverColor, ClosePressedColor);
            return button;
        }

        private static Image BuildOverlay(TMP_FontAsset font, out GameObject avisoRoot, out TMP_Text avisoTexto)
        {
            var overlayGo = new GameObject(OverlayName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlayGo.layer = 5;

            var overlayCanvas = overlayGo.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 120;

            var overlayScaler = overlayGo.GetComponent<CanvasScaler>();
            overlayScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            overlayScaler.referenceResolution = new Vector2(1920f, 1080f);
            overlayScaler.matchWidthOrHeight = 0.5f;

            var overlayRect = overlayGo.GetComponent<RectTransform>();

            var reticulaRect = CreateRect("Reticula", overlayRect);
            Anchor(reticulaRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            reticulaRect.sizeDelta = new Vector2(10f, 10f);
            reticulaRect.anchoredPosition = Vector2.zero;

            var reticula = AddImage(reticulaRect.gameObject, new Color(1f, 1f, 1f, 0.32f), false);
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            if (knob != null)
            {
                reticula.sprite = knob;
                reticula.type = Image.Type.Simple;
            }

            var avisoRect = CreateRect("Aviso", overlayRect);
            Anchor(avisoRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            avisoRect.sizeDelta = new Vector2(620f, 48f);
            avisoRect.anchoredPosition = new Vector2(0f, -56f);
            AddImage(avisoRect.gameObject, new Color(0f, 0f, 0f, 0.72f), false);

            avisoTexto = CreateText(avisoRect, "Texto", "Presiona [E] o Clic para abrir/cerrar Biblioteca", 20f, TextColor, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Anchor(avisoTexto.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            avisoTexto.rectTransform.offsetMin = new Vector2(12f, 6f);
            avisoTexto.rectTransform.offsetMax = new Vector2(-12f, -6f);

            avisoRoot = avisoRect.gameObject;
            avisoRoot.SetActive(false);
            return reticula;
        }

        private static ScrollRect CreateScrollView(Transform parent, string name, out RectTransform content)
        {
            var root = CreateRect(name, parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var viewport = CreateRect("Viewport", root);
            Anchor(viewport, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-20f, 0f);
            AddImage(viewport.gameObject, new Color(0f, 0f, 0f, 0.22f), true);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = CreateRect("Content", viewport);
            Anchor(content, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 18, 18);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = CreateVerticalScrollbar(root, scroll);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return scroll;
        }

        private static ScrollRect CreateReadingScroll(RectTransform parent, TMP_FontAsset font, out TextMeshProUGUI text)
        {
            var root = CreateRect("ScrollView_Lectura", parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;

            var viewport = CreateRect("Viewport", root);
            Anchor(viewport, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-20f, 0f);
            AddImage(viewport.gameObject, new Color(0f, 0f, 0f, 0.18f), true);
            viewport.gameObject.AddComponent<RectMask2D>();

            var textRect = CreateRect("Texto_Lectura", viewport);
            Anchor(textRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            textRect.sizeDelta = Vector2.zero;
            textRect.anchoredPosition = Vector2.zero;

            text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = "Cargando contenido...";
            text.fontSize = 30f;
            text.lineSpacing = 10f;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = false;
            text.raycastTarget = false;
            text.margin = new Vector4(24f, 20f, 24f, 20f);

            var fitter = textRect.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = textRect;
            scroll.verticalScrollbar = CreateVerticalScrollbar(root, scroll);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return scroll;
        }

        private static Scrollbar CreateVerticalScrollbar(RectTransform parent, ScrollRect scroll)
        {
            var root = CreateRect("Scrollbar", parent);
            Anchor(root, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f));
            root.sizeDelta = new Vector2(16f, -8f);
            root.anchoredPosition = new Vector2(-4f, 0f);
            AddImage(root.gameObject, new Color(0f, 0f, 0f, 0.30f), true);

            var sliding = CreateRect("Sliding Area", root);
            Anchor(sliding, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            sliding.offsetMin = new Vector2(2f, 2f);
            sliding.offsetMax = new Vector2(-2f, -2f);

            var handle = CreateRect("Handle", sliding);
            Anchor(handle, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;

            var handleImage = AddImage(handle.gameObject, new Color(0.45f, 0.80f, 1f, 0.65f), true);

            var scrollbar = root.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.value = 1f;
            scrollbar.size = 0.2f;
            scrollbar.numberOfSteps = 0;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            return scrollbar;
        }

        private static GameObject CreatePanel(RectTransform canvas, string name)
        {
            var panel = CreateRect(name, canvas);
            Anchor(panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            AddImage(panel.gameObject, PanelColor, false);
            return panel.gameObject;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image AddImage(GameObject target, Color color, bool raycastTarget)
        {
            var image = target.GetComponent<Image>();
            if (image == null)
                image = target.AddComponent<Image>();

            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string value,
            float size,
            Color color,
            TextAlignmentOptions alignment,
            TMP_FontAsset font,
            FontStyles style = FontStyles.Normal)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            float width,
            float height)
        {
            var rect = CreateRect(name, parent);
            rect.sizeDelta = new Vector2(width, height);

            var image = AddImage(rect.gameObject, Color.white, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            SetButtonColors(button, ButtonColor, ButtonHoverColor, ButtonPressedColor);

            var text = CreateText(rect, "Texto", label, 26f, TextColor, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Anchor(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            text.rectTransform.offsetMin = new Vector2(12f, 6f);
            text.rectTransform.offsetMax = new Vector2(-12f, -6f);

            return button;
        }

        private static void SetButtonColors(Button button, Color normal, Color hover, Color pressed)
        {
            var colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = hover;
            colors.pressedColor = pressed;
            colors.selectedColor = hover;
            colors.disabledColor = new Color(0.15f, 0.17f, 0.20f, 0.7f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static void EnsureMonitorBoxCollider(Transform monitor)
        {
            var box = monitor.GetComponent<BoxCollider>();
            if (box == null)
                box = monitor.gameObject.AddComponent<BoxCollider>();

            var filter = monitor.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                box.center = filter.sharedMesh.bounds.center;
                box.size = filter.sharedMesh.bounds.size;
            }

            box.isTrigger = false;
        }

        private static bool AddXRSupport(Transform monitor)
        {
            var simpleInteractable = FindTypeByName("XRSimpleInteractable");
            if (simpleInteractable == null || !typeof(Component).IsAssignableFrom(simpleInteractable))
                return false;

            var managerType = FindTypeByName("XRInteractionManager");
            if (managerType != null && UnityEngine.Object.FindAnyObjectByType(managerType) == null)
            {
                var manager = new GameObject("XR Interaction Manager");
                manager.AddComponent(managerType);
            }

            if (monitor.GetComponent(simpleInteractable) == null)
                monitor.gameObject.AddComponent(simpleInteractable);

            return true;
        }

        private static void AddRaycasters(GameObject canvasGo)
        {
            if (canvasGo.GetComponent<GraphicRaycaster>() == null)
                canvasGo.AddComponent<GraphicRaycaster>();

            var trackedType = FindDerivedType<BaseRaycaster>("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster");
            if (trackedType != null && canvasGo.GetComponent(trackedType) == null)
                canvasGo.AddComponent(trackedType);
        }

        private static void EnsureEventSystem()
        {
            var eventSystem = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                eventSystem = go.GetComponent<EventSystem>();
            }

            var desiredModule = FindDerivedType<BaseInputModule>("UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule")
                                ?? typeof(InputSystemUIInputModule);

            foreach (var module in eventSystem.GetComponents<BaseInputModule>())
            {
                if (module.GetType() != desiredModule)
                    UnityEngine.Object.DestroyImmediate(module);
            }

            var current = eventSystem.GetComponent(desiredModule) as BaseInputModule;
            if (current == null)
                current = eventSystem.gameObject.AddComponent(desiredModule) as BaseInputModule;

            if (current != null)
                current.enabled = true;
        }

        private static Type FindDerivedType<TBase>(string fullName)
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<TBase>())
            {
                if (type.FullName == fullName)
                    return type;
            }

            return null;
        }

        private static Type FindTypeByName(string name)
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (type.Name == name)
                    return type;
            }

            return null;
        }

        private static GameObject FindPlayer()
        {
            var player = GameObject.Find("Player_CJ");
            if (player != null)
                return player;

            var fps = UnityEngine.Object.FindAnyObjectByType<SimpleFPSController>();
            return fps != null ? fps.gameObject : null;
        }

        private static Camera FindMainCamera()
        {
            var camera = Camera.main;
            if (camera != null)
                return camera;

            var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
            return cameras.Length > 0 ? cameras[0] : null;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot;
        }

        private static string GetPath(Transform transform)
        {
            var path = transform.name;
            var parent = transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }
    }
}
