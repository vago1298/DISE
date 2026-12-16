using System.Text.RegularExpressions;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  OPERACIONES SOBRE EL PROYECTO DE LA MEMORIA
//
//  Crear una memoria con los capitulos de la empresa, agregar una hoja de calculo en su
//  capitulo, mover y quitar secciones, numerar (1, 1.1, 1.1.1) y sustituir los campos
//  {PROYECTO}, {UBICACION}... en los textos. Todo sin ventanas, para poder probarlo.
// ============================================================================

public static class Campos
{
    /// <summary>Los campos que se pueden escribir en los textos y su descripcion.</summary>
    public static readonly IReadOnlyList<(string Campo, string Descripcion)> Lista = new[]
    {
        ("{PROYECTO}", "Nombre del proyecto"),
        ("{UBICACION}", "Ubicación de la obra"),
        ("{PROPIETARIO}", "Propietario"),
        ("{SOLICITANTE}", "Quien solicitó el cálculo"),
        ("{CALCULO}", "Quien calculó"),
        ("{CARGO}", "Cargo de quien calculó"),
        ("{CEDULA}", "Cédula profesional"),
        ("{FECHA}", "Fecha de la memoria"),
        ("{CIUDAD}", "Ciudad donde se firma"),
        ("{EMPRESA}", "Empresa"),
    };

    private static readonly Regex Campo = new(@"\{([A-ZÁÉÍÓÚÑ]+)\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Sustituir(string texto, DatosMemoria d)
    {
        if (string.IsNullOrEmpty(texto) || texto.IndexOf('{') < 0)
        {
            return texto;
        }

        return Campo.Replace(texto, m => m.Groups[1].Value.ToUpperInvariant() switch
        {
            "PROYECTO" => d.Proyecto,
            "UBICACION" or "UBICACIÓN" => d.Ubicacion,
            "PROPIETARIO" => d.Propietario,
            "SOLICITANTE" => d.Solicitante,
            "CALCULO" or "CALCULÓ" => d.Calculo,
            "CARGO" => d.Cargo,
            "CEDULA" or "CÉDULA" => d.Cedula,
            "FECHA" => d.Fecha,
            "CIUDAD" => d.Ciudad,
            "EMPRESA" => d.Empresa,
            _ => m.Value,
        });
    }
}

public static class EditorMemoria
{
    /// <summary>Una memoria nueva con los capitulos y textos de la memoria modelo de la empresa.</summary>
    public static ProyectoMemoria Nueva(DatosMemoria? datos = null)
    {
        var p = new ProyectoMemoria { Datos = datos ?? new DatosMemoria() };

        if (string.IsNullOrWhiteSpace(p.Datos.Fecha))
        {
            var hoy = DateTime.Today;
            p.Datos.Fecha = $"{Mes(hoy.Month).ToUpperInvariant()} {hoy.Year}";
        }

        Capitulo(p, "consideraciones");
        p.Secciones.Add(new SeccionMemoria { Nivel = 2, Titulo = "INTRODUCCIÓN", Texto = TextosModelo.Introduccion });
        p.Secciones.Add(new SeccionMemoria
        {
            Nivel = 2,
            Titulo = "PLANTAS ARQUITECTÓNICAS",
            Texto = "A continuación se presentan las plantas, cortes y fachadas del proyecto arquitectónico.",
        });

        Capitulo(p, "analisis");
        p.Secciones.Add(new SeccionMemoria
        {
            Nivel = 2,
            Titulo = "DATOS DE ENTRADA",
            Texto = "Modelo tridimensional de la estructura, estados de carga y combinaciones empleados en el análisis.",
        });
        p.Secciones.Add(new SeccionMemoria { Nivel = 2, Titulo = "ANÁLISIS SÍSMICO DINÁMICO MODAL-ESPECTRAL", Texto = TextosModelo.Sismo });

        Capitulo(p, "piso");
        Capitulo(p, "elementos");
        Capitulo(p, "cimentacion");

        var esp = Capitulo(p, "especificaciones");
        esp.Texto = TextosModelo.Especificaciones;
        return p;
    }

    private static SeccionMemoria Capitulo(ProyectoMemoria p, string clave)
    {
        var c = CatalogoMemoria.CapituloDe(clave)!;
        var s = new SeccionMemoria { Nivel = 1, Titulo = c.Titulo, Plantilla = CatalogoMemoria.PrefijoCapitulo + clave };
        p.Secciones.Add(s);
        return s;
    }

    public static string Mes(int mes) => mes switch
    {
        1 => "enero", 2 => "febrero", 3 => "marzo", 4 => "abril", 5 => "mayo", 6 => "junio",
        7 => "julio", 8 => "agosto", 9 => "septiembre", 10 => "octubre", 11 => "noviembre", _ => "diciembre",
    };

    /// <summary>
    /// Agrega una seccion con los calculos de un libro al final de su capitulo. Si el capitulo
    /// no existe, se crea en el lugar que le toca. Devuelve la seccion nueva.
    /// </summary>
    public static SeccionMemoria AgregarHoja(ProyectoMemoria p, HojaCatalogo? entrada, string archivoRelativo,
        IEnumerable<string> hojas, string? titulo = null, string? capitulo = null)
    {
        var clave = capitulo ?? entrada?.Capitulo ?? "elementos";
        var s = new SeccionMemoria
        {
            Nivel = 2,
            Titulo = titulo ?? entrada?.Titulo ?? Path.GetFileNameWithoutExtension(archivoRelativo).ToUpperInvariant(),
            Texto = entrada?.Texto ?? string.Empty,
            Plantilla = entrada?.Clave,
            Fuente = new FuenteExcel
            {
                Archivo = archivoRelativo,
                Hojas = hojas.Select(h => new HojaIncluida { Nombre = h }).ToList(),
            },
        };

        Insertar(p, clave, s);
        return s;
    }

    /// <summary>Mete una seccion al final del capitulo con esa clave.</summary>
    public static void Insertar(ProyectoMemoria p, string claveCapitulo, SeccionMemoria s)
    {
        var i = p.Secciones.FindIndex(x => x.Nivel == 1 && x.Plantilla == CatalogoMemoria.PrefijoCapitulo + claveCapitulo);

        if (i < 0)
        {
            var cap = CatalogoMemoria.CapituloDe(claveCapitulo);
            var nuevo = new SeccionMemoria
            {
                Nivel = 1,
                Titulo = cap?.Titulo ?? claveCapitulo.ToUpperInvariant(),
                Plantilla = CatalogoMemoria.PrefijoCapitulo + claveCapitulo,
            };

            // Antes del primer capitulo del catalogo que vaya despues de este.
            var orden = cap?.Orden ?? int.MaxValue;
            var antes = p.Secciones.FindIndex(x => x.Nivel == 1
                                                   && CatalogoMemoria.CapituloDe(x.Plantilla?.Replace(CatalogoMemoria.PrefijoCapitulo, string.Empty))?.Orden > orden);
            i = antes < 0 ? p.Secciones.Count : antes;
            p.Secciones.Insert(i, nuevo);
        }

        var fin = i + 1;

        while (fin < p.Secciones.Count && p.Secciones[fin].Nivel > 1)
        {
            fin++;
        }

        p.Secciones.Insert(fin, s);
    }

    /// <summary>Sube (-1) o baja (+1) una seccion junto con sus subsecciones.</summary>
    public static bool Mover(ProyectoMemoria p, SeccionMemoria s, int direccion)
    {
        var i = p.Secciones.IndexOf(s);

        if (i < 0)
        {
            return false;
        }

        var bloque = Bloque(p, i);

        if (direccion < 0)
        {
            // Se cambia con la hermana de arriba (mismo nivel, mismo padre). Si arriba esta el
            // padre, ya es la primera y no se mueve: para cambiarla de capitulo se cambia su nivel.
            var j = i - 1;

            while (j >= 0 && p.Secciones[j].Nivel > s.Nivel)
            {
                j--;
            }

            if (j < 0 || p.Secciones[j].Nivel < s.Nivel)
            {
                return false;
            }

            p.Secciones.RemoveRange(i, bloque.Count);
            p.Secciones.InsertRange(j, bloque);
            return true;
        }

        var siguiente = i + bloque.Count;

        if (siguiente >= p.Secciones.Count || p.Secciones[siguiente].Nivel < s.Nivel)
        {
            return false;
        }

        var bloqueSig = Bloque(p, siguiente);
        p.Secciones.RemoveRange(i, bloque.Count);
        p.Secciones.InsertRange(i + bloqueSig.Count, bloque);
        return true;
    }

    /// <summary>Una seccion con todas sus subsecciones.</summary>
    public static List<SeccionMemoria> Bloque(ProyectoMemoria p, int indice)
    {
        var s = p.Secciones[indice];
        var lista = new List<SeccionMemoria> { s };

        for (var j = indice + 1; j < p.Secciones.Count && p.Secciones[j].Nivel > s.Nivel; j++)
        {
            lista.Add(p.Secciones[j]);
        }

        return lista;
    }

    /// <summary>
    /// El numero de cada seccion incluida («1», «2.3», «4.1.2»). Las que no se incluyen no
    /// cuentan, igual que en Word al quitar un titulo.
    /// </summary>
    public static Dictionary<SeccionMemoria, string> Numerar(ProyectoMemoria p)
    {
        var r = new Dictionary<SeccionMemoria, string>();
        var n = new int[4];
        var excluidoDesde = int.MaxValue;

        foreach (var s in p.Secciones)
        {
            var nivel = Math.Clamp(s.Nivel, 1, 3);

            // Si un capitulo no se incluye, tampoco sus secciones.
            if (nivel <= excluidoDesde)
            {
                excluidoDesde = int.MaxValue;
            }

            if (!s.Incluir || nivel > excluidoDesde)
            {
                excluidoDesde = Math.Min(excluidoDesde, nivel);
                continue;
            }

            n[nivel]++;

            for (var k = nivel + 1; k < n.Length; k++)
            {
                n[k] = 0;
            }

            r[s] = string.Join(".", Enumerable.Range(1, nivel).Select(k => Math.Max(n[k], 1)));
        }

        return r;
    }

    /// <summary>
    /// Las secciones que de verdad salen en el documento: incluidas y con algo adentro. Un
    /// capitulo vacio (sin texto y sin secciones con contenido) no sale, para que «3. SISTEMA
    /// DE PISO» no aparezca solo mientras no se agregue ninguna losa.
    /// </summary>
    public static List<SeccionMemoria> Visibles(ProyectoMemoria p)
    {
        var incluidas = new List<SeccionMemoria>();
        var excluidoDesde = int.MaxValue;

        foreach (var s in p.Secciones)
        {
            var nivel = Math.Clamp(s.Nivel, 1, 3);

            if (nivel <= excluidoDesde)
            {
                excluidoDesde = int.MaxValue;
            }

            if (!s.Incluir || nivel > excluidoDesde)
            {
                excluidoDesde = Math.Min(excluidoDesde, nivel);
                continue;
            }

            incluidas.Add(s);
        }

        bool TieneContenido(SeccionMemoria s) =>
            s.Texto.Trim().Length > 0 || s.Imagenes.Count > 0 || (s.Fuente is { } f && f.Hojas.Count > 0);

        var visibles = new List<SeccionMemoria>();

        for (var i = 0; i < incluidas.Count; i++)
        {
            var s = incluidas[i];
            var algo = TieneContenido(s);

            for (var j = i + 1; !algo && j < incluidas.Count && incluidas[j].Nivel > s.Nivel; j++)
            {
                algo = TieneContenido(incluidas[j]);
            }

            if (algo)
            {
                visibles.Add(s);
            }
        }

        return visibles;
    }

    /// <summary>Numeracion de lo que sale en el documento.</summary>
    public static Dictionary<SeccionMemoria, string> NumerarVisibles(ProyectoMemoria p)
    {
        var copia = new ProyectoMemoria { Secciones = Visibles(p) };
        return Numerar(copia);
    }
}
