using System;
using System.Collections.Generic;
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
        private const string CanvasName = "Library_Monitor_Canvas";
        private const string MonitorName = "SM_LPI_Tech_MonitorWide_01";
        private const float CanvasPixelWidth = 1600f;

        private static readonly Color PanelColor = new Color(0.015f, 0.025f, 0.04f, 0.94f);
        private static readonly Color HeaderColor = new Color(0.025f, 0.055f, 0.09f, 0.98f);
        private static readonly Color ReadingColor = new Color(0.035f, 0.045f, 0.065f, 0.97f);
        private static readonly Color TextColor = new Color(0.94f, 0.97f, 1f, 1f);
        private static readonly Color MutedColor = new Color(0.72f, 0.80f, 0.90f, 1f);
        private static readonly Color AccentColor = new Color(0.45f, 0.80f, 1f, 1f);
        private static readonly Color ButtonColor = new Color(0.10f, 0.22f, 0.38f, 1f);
        private static readonly Color ButtonHoverColor = new Color(0.17f, 0.36f, 0.58f, 1f);
        private static readonly Color ButtonPressedColor = new Color(0.07f, 0.15f, 0.28f, 1f);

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

            var placement = CalculateScreenPlacement(monitor);
            if (!placement.valid)
            {
                Debug.LogError("[LibraryUIBuilder] No se pudo calcular la pantalla del monitor " + GetPath(monitor) + ".");
                return;
            }

            var existing = GameObject.Find(CanvasName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.layer = 5;
            Undo.RegisterCreatedObjectUndo(canvasGo, "Crear Canvas de biblioteca");

            var canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.SetParent(monitor, false);
            canvasRect.localPosition = placement.localCenter;
            canvasRect.localRotation = Quaternion.LookRotation(Vector3.back * placement.frontSign, Vector3.up);

            var worldWidth = placement.localWidth * Mathf.Abs(monitor.lossyScale.x);
            var worldHeight = placement.localHeight * Mathf.Abs(monitor.lossyScale.y);
            var canvasPixelHeight = CanvasPixelWidth * (worldHeight / Mathf.Max(worldWidth, 0.0001f));
            canvasRect.sizeDelta = new Vector2(CanvasPixelWidth, canvasPixelHeight);

            var lossy = monitor.lossyScale;
            var scaleX = worldWidth / (CanvasPixelWidth * Mathf.Max(Mathf.Abs(lossy.x), 0.0001f));
            var scaleY = worldHeight / (canvasPixelHeight * Mathf.Max(Mathf.Abs(lossy.y), 0.0001f));
            canvasRect.localScale = new Vector3(scaleX, scaleY, scaleX);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = FindMainCamera();
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            scaler.dynamicPixelsPerUnit = 1f;
            scaler.referencePixelsPerUnit = 100f;

            AddRaycaster(canvasGo);
            EnsureEventSystem();

            var api = canvasGo.AddComponent<LibraryApiClient>();
            var controller = canvasGo.AddComponent<LibraryUIController>();

            var categorias = BuildCategoriasPanel(canvasRect, font, out var categoriasContent, out var categoriasScroll, out var categoriasEstado);
            var libros = BuildLibrosPanel(canvasRect, font, out var librosContent, out var librosScroll, out var librosEstado, out var librosTitulo, out var botonVolverCategorias);
            var lectura = BuildLecturaPanel(canvasRect, font, out var lecturaTitulo, out var lecturaAutor, out var lecturaTexto, out var lecturaScroll, out var paginaIndicador, out var botonAnterior, out var botonSiguiente, out var botonVolverLibros);

            controller.Configure(
                api,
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

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = canvasGo;

            Debug.Log("[LibraryUIBuilder] Canvas creado en " + GetPath(monitor) + ". " +
                      "Pantalla local: " + placement.localWidth.ToString("F3") + " x " + placement.localHeight.ToString("F3") +
                      " m, normal local " + (placement.frontSign > 0 ? "+Z" : "-Z") + ", submesh " + placement.subMeshIndex + ".");
        }

        private static TMP_FontAsset EnsureTmpEssentials()
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null)
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                AssetDatabase.Refresh();
            }

            var font = TMP_Settings.defaultFontAsset;
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            return font;
        }

        private static Transform FindMonitor()
        {
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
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

        private static ScreenPlacement CalculateScreenPlacement(Transform monitor)
        {
            var placement = new ScreenPlacement();
            var filter = monitor.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return placement;

            var mesh = filter.sharedMesh;
            var bounds = mesh.bounds;
            var vertices = mesh.vertices;
            var chosen = bounds;
            var chosenIndex = -1;
            var bestScore = float.MinValue;

            for (var subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                var triangles = mesh.GetTriangles(subMesh);
                if (triangles.Length == 0)
                    continue;

                var subBounds = new Bounds(vertices[triangles[0]], Vector3.zero);
                for (var i = 1; i < triangles.Length; i++)
                    subBounds.Encapsulate(vertices[triangles[i]]);

                if (subBounds.size.x < bounds.size.x * 0.30f || subBounds.size.y < bounds.size.y * 0.25f)
                    continue;

                var score = (subBounds.size.x * subBounds.size.y) / (subBounds.size.z + 0.005f);
                if (score <= bestScore)
                    continue;

                bestScore = score;
                chosen = subBounds;
                chosenIndex = subMesh;
            }

            float frontSign;
            Vector3 localCenter;

            if (chosenIndex >= 0 && chosen.size.z < bounds.size.z * 0.35f)
            {
                var distanceToMax = Mathf.Abs(bounds.max.z - chosen.max.z);
                var distanceToMin = Mathf.Abs(chosen.min.z - bounds.min.z);
                frontSign = distanceToMax <= distanceToMin ? 1f : -1f;

                placement.localWidth = chosen.size.x * 0.96f;
                placement.localHeight = chosen.size.y * 0.93f;
                localCenter = new Vector3(chosen.center.x, chosen.center.y,
                    chosen.center.z + frontSign * (chosen.extents.z + 0.004f));
            }
            else
            {
                frontSign = 1f;

                placement.localWidth = bounds.size.x * 0.80f;
                placement.localHeight = bounds.size.y * 0.50f;
                localCenter = new Vector3(bounds.center.x, bounds.center.y + bounds.size.y * 0.10f,
                    bounds.center.z + frontSign * (bounds.extents.z + 0.004f));
            }

            placement.valid = placement.localWidth > 0.01f && placement.localHeight > 0.01f;
            placement.frontSign = frontSign;
            placement.subMeshIndex = chosenIndex;
            placement.localCenter = localCenter;
            return placement;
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
            header.sizeDelta = new Vector2(0f, 170f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            var title = CreateText(header, "Titulo", "Biblioteca Virtual", 52f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            title.rectTransform.offsetMin = new Vector2(50f, -105f);
            title.rectTransform.offsetMax = new Vector2(-50f, -24f);

            var subtitle = CreateText(header, "Subtitulo", "Elige una categoría para explorar el catálogo", 25f, MutedColor, TextAlignmentOptions.Left, font);
            Anchor(subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f));
            subtitle.rectTransform.offsetMin = new Vector2(50f, 22f);
            subtitle.rectTransform.offsetMax = new Vector2(-50f, 68f);

            estado = CreateText(panel.transform, "Estado", "Cargando categorías...", 24f, AccentColor, TextAlignmentOptions.Left, font);
            Anchor(estado.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            estado.rectTransform.offsetMin = new Vector2(50f, -216f);
            estado.rectTransform.offsetMax = new Vector2(-50f, -178f);

            scroll = CreateScrollView(panel.transform, "ScrollView_Categorias", out content);
            Anchor(scroll.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            var scrollRect = scroll.GetComponent<RectTransform>();
            scrollRect.offsetMin = new Vector2(50f, 40f);
            scrollRect.offsetMax = new Vector2(-50f, -228f);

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
            header.sizeDelta = new Vector2(0f, 170f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            botonVolver = CreateButton(header, "Boton_Volver", "← Volver", font, 190f, 58f);
            Anchor(botonVolver.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            botonVolver.GetComponent<RectTransform>().anchoredPosition = new Vector2(50f, 5f);

            titulo = CreateText(header, "Titulo", "Libros", 46f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(titulo.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f));
            titulo.rectTransform.offsetMin = new Vector2(272f, 30f);
            titulo.rectTransform.offsetMax = new Vector2(-50f, -34f);

            estado = CreateText(panel.transform, "Estado", "Cargando libros...", 24f, AccentColor, TextAlignmentOptions.Left, font);
            Anchor(estado.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            estado.rectTransform.offsetMin = new Vector2(50f, -216f);
            estado.rectTransform.offsetMax = new Vector2(-50f, -178f);

            scroll = CreateScrollView(panel.transform, "ScrollView_Libros", out content);
            Anchor(scroll.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            var scrollRect = scroll.GetComponent<RectTransform>();
            scrollRect.offsetMin = new Vector2(50f, 40f);
            scrollRect.offsetMax = new Vector2(-50f, -228f);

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
            header.sizeDelta = new Vector2(0f, 170f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header.gameObject, HeaderColor, false);

            titulo = CreateText(header, "Titulo", "Título del libro", 44f, TextColor, TextAlignmentOptions.Left, font, FontStyles.Bold);
            Anchor(titulo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            titulo.rectTransform.offsetMin = new Vector2(50f, -104f);
            titulo.rectTransform.offsetMax = new Vector2(-380f, -22f);

            autor = CreateText(header, "Autor", "Autor", 26f, MutedColor, TextAlignmentOptions.Left, font);
            Anchor(autor.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f));
            autor.rectTransform.offsetMin = new Vector2(50f, 24f);
            autor.rectTransform.offsetMax = new Vector2(-380f, 70f);

            botonVolverLibros = CreateButton(header, "Boton_Volver_Libros", "← Volver a Libros", font, 300f, 58f);
            Anchor(botonVolverLibros.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            botonVolverLibros.GetComponent<RectTransform>().anchoredPosition = new Vector2(-50f, 0f);

            var readingFrame = CreateRect("Area_Lectura", panel.transform);
            Anchor(readingFrame, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            readingFrame.offsetMin = new Vector2(50f, 142f);
            readingFrame.offsetMax = new Vector2(-50f, -190f);
            AddImage(readingFrame.gameObject, ReadingColor, false);

            scroll = CreateReadingScroll(readingFrame, font, out texto);
            Anchor(scroll.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var readingRect = scroll.GetComponent<RectTransform>();
            readingRect.offsetMin = new Vector2(12f, 12f);
            readingRect.offsetMax = new Vector2(-12f, -12f);

            var bar = CreateRect("Barra_Controles", panel.transform);
            Anchor(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bar.sizeDelta = new Vector2(0f, 116f);
            bar.anchoredPosition = Vector2.zero;
            AddImage(bar.gameObject, HeaderColor, false);

            botonAnterior = CreateButton(bar, "Boton_Anterior", "← Anterior", font, 200f, 64f);
            Anchor(botonAnterior.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            botonAnterior.GetComponent<RectTransform>().anchoredPosition = new Vector2(50f, 0f);

            paginaIndicador = CreateText(bar, "Pagina", "Página 1 / 1", 28f, TextColor, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Anchor(paginaIndicador.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            paginaIndicador.rectTransform.sizeDelta = new Vector2(320f, 64f);
            paginaIndicador.rectTransform.anchoredPosition = Vector2.zero;

            botonSiguiente = CreateButton(bar, "Boton_Siguiente", "Siguiente →", font, 200f, 64f);
            Anchor(botonSiguiente.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            botonSiguiente.GetComponent<RectTransform>().anchoredPosition = new Vector2(-350f, 0f);

            var botonVolverInferior = CreateButton(bar, "Boton_Volver_Libros_Inferior", "Volver a Libros", font, 270f, 64f);
            Anchor(botonVolverInferior.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            botonVolverInferior.GetComponent<RectTransform>().anchoredPosition = new Vector2(-50f, 0f);

            return panel;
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
            viewport.offsetMax = Vector2.zero;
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
            viewport.offsetMax = Vector2.zero;
            AddImage(viewport.gameObject, new Color(0f, 0f, 0f, 0.18f), true);
            viewport.gameObject.AddComponent<RectMask2D>();

            var textRect = CreateRect("Texto_Lectura", viewport);
            Anchor(textRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            textRect.sizeDelta = Vector2.zero;
            textRect.anchoredPosition = Vector2.zero;

            text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = "Cargando contenido...";
            text.fontSize = 32f;
            text.lineSpacing = 12f;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = false;
            text.raycastTarget = false;
            text.margin = new Vector4(30f, 26f, 30f, 26f);

            var fitter = textRect.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = textRect;
            return scroll;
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

            var image = AddImage(rect.gameObject, ButtonColor, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            colors.colorMultiplier = 1f;
            button.colors = colors;

            var text = CreateText(rect, "Texto", label, 26f, TextColor, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Anchor(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            text.rectTransform.offsetMin = new Vector2(12f, 6f);
            text.rectTransform.offsetMax = new Vector2(-12f, -6f);

            return button;
        }

        private static void AddRaycaster(GameObject canvasGo)
        {
            var trackedType = FindType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster");
            if (trackedType != null)
            {
                canvasGo.AddComponent(trackedType);
                return;
            }

            canvasGo.AddComponent<GraphicRaycaster>();
        }

        private static void EnsureEventSystem()
        {
            var eventSystem = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                eventSystem = go.GetComponent<EventSystem>();
            }

            var modules = eventSystem.GetComponents<BaseInputModule>();
            foreach (var module in modules)
            {
                if (module is StandaloneInputModule)
                    UnityEngine.Object.DestroyImmediate(module);
            }

            if (eventSystem.GetComponent<BaseInputModule>() != null)
                return;

            var xrModule = FindType("UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule");
            if (xrModule != null)
                eventSystem.gameObject.AddComponent(xrModule);
            else
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        private static Type FindType(string fullName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < assemblies.Length; i++)
            {
                var type = assemblies[i].GetType(fullName);
                if (type != null)
                    return type;
            }

            return null;
        }

        private static Camera FindMainCamera()
        {
            var camera = Camera.main;
            if (camera != null)
                return camera;

            var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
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

        private struct ScreenPlacement
        {
            public bool valid;
            public float frontSign;
            public int subMeshIndex;
            public Vector3 localCenter;
            public float localWidth;
            public float localHeight;
        }
    }
}
