using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace BibliotecaVR
{
    public class LibraryApiClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "https://api-library.iandigitals.com";
        [SerializeField] private int timeoutSeconds = 15;

        public string BaseUrl
        {
            get { return baseUrl; }
            set { baseUrl = value; }
        }

        public IEnumerator GetCategorias(Action<List<CategoriaDto>> onSuccess, Action<string> onError)
        {
            return GetArray("/api/public/categorias", onSuccess, onError);
        }

        public IEnumerator GetLibros(int categoriaId, Action<List<LibroDto>> onSuccess, Action<string> onError)
        {
            return GetArray("/api/public/categorias/" + categoriaId + "/libros", onSuccess, onError);
        }

        public IEnumerator GetContenido(int libroId, Action<LibroContenidoDto> onSuccess, Action<string> onError)
        {
            return GetJson("/api/public/libros/" + libroId + "/contenido", text =>
            {
                try
                {
                    var contenido = JsonUtility.FromJson<LibroContenidoDto>(text);
                    if (contenido == null)
                    {
                        onError?.Invoke("La API devolvió un contenido vacío.");
                        return;
                    }

                    onSuccess?.Invoke(contenido);
                }
                catch (Exception exception)
                {
                    onError?.Invoke("No se pudo interpretar el contenido del libro: " + exception.Message);
                }
            }, onError);
        }

        private IEnumerator GetArray<T>(string path, Action<List<T>> onSuccess, Action<string> onError)
        {
            return GetJson(path, text =>
            {
                try
                {
                    var json = text.Trim();
                    if (json.StartsWith("["))
                        json = "{\"items\":" + json + "}";

                    var wrapper = JsonUtility.FromJson<JsonArray<T>>(json);
                    onSuccess?.Invoke(wrapper != null && wrapper.items != null ? wrapper.items : new List<T>());
                }
                catch (Exception exception)
                {
                    onError?.Invoke("No se pudo interpretar la respuesta de la API: " + exception.Message);
                }
            }, onError);
        }

        private IEnumerator GetJson(string path, Action<string> onSuccess, Action<string> onError)
        {
            var url = baseUrl.TrimEnd('/') + path;

            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = timeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke("No se pudo conectar con " + url + ": " + request.error);
                    yield break;
                }

                var text = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                if (string.IsNullOrWhiteSpace(text))
                {
                    onError?.Invoke("La API devolvió una respuesta vacía.");
                    yield break;
                }

                onSuccess?.Invoke(text);
            }
        }
    }
}
