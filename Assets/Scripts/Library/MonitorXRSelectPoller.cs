using System.Reflection;
using UnityEngine;

namespace BibliotecaVR
{
    /// <summary>
    /// Puente opcional para XR Interaction Toolkit. Si existe un XRSimpleInteractable
    /// en el monitor, detecta cuándo el control VR lo selecciona y alterna la ventana.
    /// Si XRI no está instalado, el componente no hace nada.
    /// </summary>
    public class MonitorXRSelectPoller : MonoBehaviour
    {
        [SerializeField] private LibraryWindowController controller;

        private MonoBehaviour interactable;
        private PropertyInfo selectedProperty;
        private bool wasSelected;

        public void Configure(LibraryWindowController windowController)
        {
            controller = windowController;
        }

        private void Start()
        {
            if (controller == null)
                controller = FindAnyObjectByType<LibraryWindowController>();

            foreach (var behaviour in GetComponents<MonoBehaviour>())
            {
                if (behaviour == null || behaviour == this)
                    continue;

                var type = behaviour.GetType();
                if (type.Name.IndexOf("Interactable", System.StringComparison.Ordinal) < 0)
                    continue;

                var property = type.GetProperty("isSelected", BindingFlags.Public | BindingFlags.Instance);
                if (property == null || property.PropertyType != typeof(bool))
                    continue;

                interactable = behaviour;
                selectedProperty = property;
                break;
            }
        }

        private void Update()
        {
            if (interactable == null || selectedProperty == null)
                return;

            bool selected = selectedProperty.GetValue(interactable) is bool value && value;
            if (selected && !wasSelected)
                controller?.ToggleWindow();

            wasSelected = selected;
        }
    }
}
