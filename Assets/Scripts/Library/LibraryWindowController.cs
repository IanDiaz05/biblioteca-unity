using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BibliotecaVR
{
    /// <summary>
    /// Controla la ventana holográfica: apertura/cierre con el monitor, la tecla E,
    /// el clic de ratón y el botón Sur (A/X) del gamepad. También mueve un puntero
    /// desde el centro de la pantalla (retícula) hacia la UI en World Space.
    /// </summary>
    public class LibraryWindowController : MonoBehaviour
    {
        [Header("Ventana")]
        [SerializeField] private GameObject ventana;
        [SerializeField] private Transform monitor;

        [Header("Cámara y retícula")]
        [SerializeField] private Camera camara;
        [SerializeField] private Image reticula;
        [SerializeField] private GameObject avisoRoot;
        [SerializeField] private TMP_Text avisoTexto;

        [Header("Distancias")]
        [SerializeField] private float distanciaInteraccion = 4f;
        [SerializeField] private float distanciaVentana = 7f;

        [Header("Colores de retícula")]
        [SerializeField] private Color reticulaNormal = new Color(1f, 1f, 1f, 0.32f);
        [SerializeField] private Color reticulaSobreUI = new Color(0.45f, 0.80f, 1f, 0.95f);

        private static readonly string TextoAviso = "Presiona [E] o Clic para abrir/cerrar Biblioteca";

        private readonly List<RaycastResult> resultadosUI = new List<RaycastResult>();
        private readonly RaycastHit[] impactos = new RaycastHit[16];

        private Canvas canvas;
        private BaseRaycaster raycaster;
        private EventSystem eventSystem;
        private GameObject objetoBajoReticula;
        private ScrollRect scrollBajoReticula;
        private bool usaXR;
        private bool initialized;

        public bool VentanaAbierta
        {
            get { return ventana != null && ventana.activeSelf; }
        }

        public void Configure(
            GameObject ventanaFlotante,
            Transform monitorTransform,
            Camera playerCamera,
            Image reticulaImage,
            GameObject avisoPanel,
            TMP_Text avisoLabel,
            float distancia)
        {
            ventana = ventanaFlotante;
            monitor = monitorTransform;
            camara = playerCamera;
            reticula = reticulaImage;
            avisoRoot = avisoPanel;
            avisoTexto = avisoLabel;
            distanciaInteraccion = distancia;
            initialized = false;
            Initialize();
        }

        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (initialized)
                return;

            if (ventana == null)
                ventana = FindInactiveObject("Biblioteca_Ventana");

            if (monitor == null)
                monitor = FindMonitor();

            if (camara == null)
                camara = GetComponentInChildren<Camera>();
            if (camara == null)
                camara = Camera.main;

            if (ventana != null)
            {
                canvas = ventana.GetComponent<Canvas>();
                raycaster = ventana.GetComponent<GraphicRaycaster>();
                if (raycaster == null)
                    raycaster = ventana.GetComponent<BaseRaycaster>();
            }

            eventSystem = EventSystem.current;
            if (eventSystem == null)
                eventSystem = FindAnyObjectByType<EventSystem>();

            if (Application.isPlaying)
            {
                ConfigurarModuloDeEntrada();

                // La ventana debe empezar oculta siempre que se entre en Play Mode.
                if (ventana != null && ventana.activeSelf)
                    ventana.SetActive(false);

                initialized = true;
            }

            if (avisoRoot != null)
                avisoRoot.SetActive(false);
        }

        private void ConfigurarModuloDeEntrada()
        {
            if (eventSystem == null)
                return;

            usaXR = false;
            var modulos = eventSystem.GetComponents<BaseInputModule>();
            foreach (var modulo in modulos)
            {
                if (modulo != null && modulo.enabled &&
                    modulo.GetType().Name.IndexOf("XRUIInputModule", System.StringComparison.Ordinal) >= 0)
                {
                    usaXR = true;
                    break;
                }
            }

            if (usaXR)
            {
                // En VR manda el XRUIInputModule y los rayos de los controles.
                if (reticula != null)
                    reticula.enabled = false;
                return;
            }

            // En PC/Gamepad usamos nuestro propio puntero desde el centro de la
            // pantalla. Desactivamos el módulo para que no procese el ratón dos veces.
            foreach (var modulo in modulos)
            {
                if (modulo != null && modulo.GetType().Name == "InputSystemUIInputModule")
                    modulo.enabled = false;
            }
        }

        private void Update()
        {
            if (!initialized)
                Initialize();

            if (ventana == null || monitor == null)
                return;

            var cam = camara != null ? camara : Camera.main;
            if (cam == null)
                return;

            if (canvas != null && canvas.worldCamera != cam)
                canvas.worldCamera = cam;

            bool abierta = ventana.activeSelf;
            bool sobreUI = false;

            if (abierta && !usaXR)
                sobreUI = RaycastUI(cam, out objetoBajoReticula, out scrollBajoReticula);
            else
            {
                objetoBajoReticula = null;
                scrollBajoReticula = null;
            }

            bool mirandoMonitor = MirandoMonitor(cam, out var distanciaMonitor);
            bool cercaEscritorio = Vector3.Distance(cam.transform.position, monitor.position) <= distanciaInteraccion;
            bool mirandoVentana = abierta && MirandoVentana(cam);

            ActualizarAviso(mirandoMonitor && distanciaMonitor <= distanciaInteraccion && !sobreUI);
            ActualizarReticula(abierta && sobreUI);

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var gamepad = Gamepad.current;

            bool teclaE = keyboard != null && keyboard.eKey.wasPressedThisFrame;
            bool clicRaton = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool botonSur = gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
            bool clic = clicRaton || botonSur;

            if (teclaE)
            {
                // E abre/cierra cerca del escritorio o cuando se mira la ventana.
                if (cercaEscritorio || mirandoVentana || mirandoMonitor)
                    ToggleWindow();
            }
            else if (clic)
            {
                if (abierta && sobreUI && !usaXR)
                {
                    ClickEnUI();
                }
                else if (mirandoMonitor || (abierta && cercaEscritorio))
                {
                    ToggleWindow();
                }
            }

            if (abierta && sobreUI && !usaXR)
                ProcesarScroll(mouse, gamepad);
        }

        public void ToggleWindow()
        {
            if (ventana == null)
                return;

            if (ventana.activeSelf)
                CloseWindow();
            else
                OpenWindow();
        }

        public void OpenWindow()
        {
            if (ventana == null)
                return;

            if (!ventana.activeSelf)
                ventana.SetActive(true);

            // Al activarse, LibraryUIController.OnEnable limpia y recarga la API.
            if (reticula != null && !usaXR)
                reticula.enabled = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void CloseWindow()
        {
            if (ventana != null && ventana.activeSelf)
                ventana.SetActive(false);

            if (avisoRoot != null)
                avisoRoot.SetActive(false);
        }

        private void ActualizarReticula(bool sobreUI)
        {
            if (reticula == null)
                return;

            reticula.color = sobreUI ? reticulaSobreUI : reticulaNormal;
        }

        private void ActualizarAviso(bool mostrar)
        {
            if (avisoRoot != null && avisoRoot.activeSelf != mostrar)
                avisoRoot.SetActive(mostrar);

            if (mostrar && avisoTexto != null)
                avisoTexto.text = TextoAviso;
        }

        private bool RaycastUI(Camera cam, out GameObject objetivo, out ScrollRect scroll)
        {
            objetivo = null;
            scroll = null;

            if (raycaster == null || eventSystem == null)
                return false;

            var puntero = new PointerEventData(eventSystem)
            {
                position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                button = PointerEventData.InputButton.Left
            };

            resultadosUI.Clear();
            raycaster.Raycast(puntero, resultadosUI);
            if (resultadosUI.Count == 0)
                return false;

            objetivo = resultadosUI[0].gameObject;
            if (objetivo == null)
                return false;

            scroll = objetivo.GetComponentInParent<ScrollRect>();
            return true;
        }

        private void ClickEnUI()
        {
            if (objetoBajoReticula == null || eventSystem == null)
                return;

            var puntero = new PointerEventData(eventSystem)
            {
                position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
                button = PointerEventData.InputButton.Left,
                clickCount = 1
            };

            ExecuteEvents.ExecuteHierarchy(objetoBajoReticula, puntero, ExecuteEvents.pointerClickHandler);
        }

        private void ProcesarScroll(Mouse mouse, Gamepad gamepad)
        {
            if (scrollBajoReticula == null)
                return;

            float delta = 0f;

            if (mouse != null)
            {
                float rueda = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(rueda) > 0.01f)
                    delta = Mathf.Sign(rueda) * 0.12f;
            }

            if (Mathf.Approximately(delta, 0f) && gamepad != null)
            {
                float dpad = gamepad.dpad.ReadValue().y;
                if (Mathf.Abs(dpad) > 0.5f)
                    delta = Mathf.Sign(dpad) * 1.15f * Time.deltaTime;
            }

            if (Mathf.Approximately(delta, 0f))
                return;

            scrollBajoReticula.verticalNormalizedPosition =
                Mathf.Clamp01(scrollBajoReticula.verticalNormalizedPosition + delta);
        }

        private bool MirandoMonitor(Camera cam, out float distancia)
        {
            distancia = float.MaxValue;

            var origen = cam.transform.position;
            var direccion = cam.transform.forward;
            var hits = Physics.RaycastNonAlloc(origen, direccion, impactos, distanciaInteraccion, ~0, QueryTriggerInteraction.Ignore);

            var mejor = float.MaxValue;
            Transform masCercano = null;

            for (var i = 0; i < hits; i++)
            {
                var hit = impactos[i];
                if (hit.collider == null)
                    continue;

                var t = hit.transform;
                if (t == transform || t.IsChildOf(transform))
                    continue;

                if (hit.distance >= mejor)
                    continue;

                mejor = hit.distance;
                masCercano = t;
            }

            if (masCercano == null)
                return false;

            distancia = mejor;
            return masCercano == monitor || masCercano.IsChildOf(monitor);
        }

        private bool MirandoVentana(Camera cam)
        {
            var hacia = ventana.transform.position - cam.transform.position;
            if (hacia.sqrMagnitude > distanciaVentana * distanciaVentana)
                return false;

            return Vector3.Dot(cam.transform.forward, hacia.normalized) >= 0.86f;
        }

        private static Transform FindMonitor()
        {
            var transformaciones = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (var t in transformaciones)
            {
                if (t != null && t.name.StartsWith("SM_LPI_Tech_MonitorWide_01", System.StringComparison.OrdinalIgnoreCase))
                    return t;
            }

            return null;
        }

        private static GameObject FindInactiveObject(string name)
        {
            var transformaciones = FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (var t in transformaciones)
            {
                if (t != null && t.name == name)
                    return t.gameObject;
            }

            return null;
        }
    }
}
