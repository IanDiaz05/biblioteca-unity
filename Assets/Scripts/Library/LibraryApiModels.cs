using System;
using System.Collections.Generic;

namespace BibliotecaVR
{
    [Serializable]
    public class CategoriaDto
    {
        public int id;
        public string nombre;
    }

    [Serializable]
    public class LibroDto
    {
        public int id;
        public string titulo;
        public string autor;
        public int categoria_id;
        public string descripcion;
        public int anio;
        public string portada_url;
    }

    [Serializable]
    public class PaginaDto
    {
        public int numero_pagina;
        public string texto;
    }

    [Serializable]
    public class LibroContenidoDto
    {
        public int id;
        public string titulo;
        public string autor;
        public List<PaginaDto> paginas;
    }

    [Serializable]
    public class JsonArray<T>
    {
        public List<T> items;
    }
}
