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
    /// <summary>
    /// Los campos que se pueden escribir en los textos y su descripcion. Los de la obra (area,
    /// altura, capacidad, zona...) son los que pregunta el Word de la empresa al abrirse (sus
    /// campos FILLIN); aqui se llenan una vez en «Datos de la obra» y se repiten donde vayan.
    /// </summary>
    public static readonly IReadOnlyList<(string Campo, string Descripcion, Func<DatosMemoria, string> Valor)> Lista =
        new (string, string, Func<DatosMemoria, string>)[]
        {
            ("{PROYECTO}", "nombre del proyecto", d => d.Proyecto),
            ("{UBICACION}", "ubicación", d => d.Ubicacion),
            ("{PROPIETARIO}", "propietario", d => d.Propietario),
            ("{SOLICITANTE}", "quién solicitó el cálculo", d => d.Solicitante),
            ("{CALCULO}", "quién calculó", d => d.Calculo),
            ("{CARGO}", "cargo", d => d.Cargo),
            ("{CEDULA}", "cédula profesional", d => d.Cedula),
            ("{FECHA}", "fecha", d => d.Fecha),
            ("{CIUDAD}", "ciudad donde se firma", d => d.Ciudad),
            ("{EMPRESA}", "empresa", d => d.Empresa),
            ("{AREA}", "área de construcción", d => d.AreaConstruccion),
            ("{ALTURA}", "altura del edificio", d => d.AlturaEdificio),
            ("{LONGX}", "longitud en X", d => d.LongitudX),
            ("{LONGY}", "longitud en Y", d => d.LongitudY),
            ("{CAPACIDAD}", "capacidad de carga del suelo", d => d.CapacidadSuelo),
            ("{ZONA}", "zona sísmica", d => d.ZonaSismica),
            ("{SUELO}", "tipo de suelo", d => d.TipoSuelo),
            ("{GRUPO}", "clasificación de la estructura", d => d.Clasificacion),
            ("{Q}", "Q", d => d.Q),
        };

    private static readonly Regex Campo = new(@"\{([A-ZÁÉÍÓÚÑ]+)\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string SinAcentos(string s) =>
        s.ToUpperInvariant().Replace('Á', 'A').Replace('É', 'E').Replace('Í', 'I').Replace('Ó', 'O').Replace('Ú', 'U');

    /// <summary>
    /// Cambia los campos por su valor. Un dato vacio sale entre parentesis con su nombre
    /// («(área de construcción)»), para que se vea que falta llenarlo.
    /// </summary>
    public static string Sustituir(string texto, DatosMemoria d)
    {
        if (string.IsNullOrEmpty(texto) || texto.IndexOf('{') < 0)
        {
            return texto;
        }

        return Campo.Replace(texto, m =>
        {
            var nombre = "{" + SinAcentos(m.Groups[1].Value) + "}";
            var c = Lista.FirstOrDefault(x => x.Campo == nombre);

            if (c.Campo is null)
            {
                return m.Value;
            }

            var v = c.Valor(d)?.Trim() ?? string.Empty;
            return v.Length > 0 ? v : "(" + c.Descripcion + ")";
        });
    }
}

public static partial class EditorMemoria
{
    /// <summary>Una memoria nueva con los capitulos y textos de la memoria modelo de la empresa.</summary>
    public static ProyectoMemoria Nueva(DatosMemoria? datos = null)
    {
        var p = new ProyectoMemoria { Datos = datos ?? new DatosMemoria(), SeccionesEnOrden = true };

        if (string.IsNullOrWhiteSpace(p.Datos.Fecha))
        {
            var hoy = DateTime.Today;
            p.Datos.Fecha = $"{Mes(hoy.Month).ToUpperInvariant()} {hoy.Year}";
        }

        // La estructura COMPLETA de la memoria modelo (Casa Thania Ramos), con todos sus
        // lugares. Lo que no tiene contenido no aparece: «2.3.4 Revisión cortante basal»
        // aparece en cuanto se le pone una figura o un texto, «3.1 Losa maciza» en cuanto se
        // agrega su hoja de calculo. Asi la numeracion siempre queda corrida, sin huecos.
        // Lo que trae una memoria nueva SALE SIEMPRE (no hay lugares en gris): lo comun a todas
        // las memorias (del 1.1 al 2.2.1), el analisis sismico dinamico con sus subsecciones, y
        // las portadas de los capitulos 3, 4 y 5 (su nombre se cambia si la obra es otra cosa).
        // Lo demas lo agrega quien hace la memoria: hojas de calculo, secciones y capitulos.
        void S(int nivel, string titulo, string? lugar = null, string texto = "") =>
            p.Secciones.Add(new SeccionMemoria { Nivel = nivel, Titulo = titulo, Plantilla = lugar, Texto = texto, Siempre = true });

        Capitulo(p, "consideraciones");
        S(2, "INTRODUCCIÓN", "introduccion", TextosModelo.Introduccion);
        S(2, "PLANTAS ARQUITECTÓNICAS", "plantas");
        S(2, "ANÁLISIS DE CARGAS", "cargas");

        Capitulo(p, "analisis");
        S(2, "DATOS DE ENTRADA", "datos-entrada");
        S(3, "RENDERIZADO Y MODELO EN 3D", "modelo-3d");
        S(3, "ESTADOS DE CARGA Y COMBINACIONES", "combinaciones");
        S(2, "DATOS DE SALIDA", "datos-salida");
        S(3, "IDENTIFICACIÓN DE ELEMENTOS", "identificacion");
        S(2, "ANÁLISIS SÍSMICO DINÁMICO MODAL-ESPECTRAL", "sismo");
        S(3, "CONDICIONES DE REGULARIDAD", "regularidad");
        S(3, "ESPECTRO DE DISEÑO SÍSMICO", "espectro");
        S(3, "MODOS DE VIBRAR DE LA ESTRUCTURA", "modos");
        S(3, "REVISIÓN CORTANTE BASAL", "cortante-basal");
        S(3, "MOMENTOS TORSIONANTES", "torsion");
        S(3, "DESPLAZAMIENTOS (ELS)", "desplazamientos-els");
        S(3, "DESPLAZAMIENTOS (PREVENCIÓN COLAPSO)", "desplazamientos-colapso");

        Capitulo(p, "piso").Siempre = true;
        Capitulo(p, "elementos").Siempre = true;
        Capitulo(p, "cimentacion").Siempre = true;

        var esp = Capitulo(p, "especificaciones");
        esp.Texto = TextosModelo.Especificaciones;
        esp.Siempre = true;
        return p;
    }

    /// <summary>
    /// Una seccion «tiene algo» si trae texto, figuras u hojas de calculo. Solo esas (y las
    /// marcadas «aparece siempre») salen en el documento, con sus capitulos y padres.
    /// </summary>
    public static bool TieneContenido(SeccionMemoria s) => s.Siempre || TieneContenidoPropio(s);

    /// <summary>
    /// Como TieneContenido, pero sin contar sus hojas de calculo si «sinCalculos» lo dice (su libro tiene los datos de
    /// ejemplo de la plantilla: Proyecto/DatosDeEjemplo.cs): asi una seccion que solo traia ese libro no sale.
    /// </summary>
    private static bool TieneContenido(SeccionMemoria s, Func<SeccionMemoria, bool>? sinCalculos) =>
        sinCalculos is null || s.Fuente is not { Hojas.Count: > 0 } || !sinCalculos(s)
            ? TieneContenido(s)
            : s.Siempre || s.Texto.Trim().Length > 0 || s.Imagenes.Count > 0;

    /// <summary>Trae texto, figuras u hojas de calculo (sin contar «aparece siempre»).</summary>
    public static bool TieneContenidoPropio(SeccionMemoria s) =>
        s.Texto.Trim().Length > 0 || s.Imagenes.Count > 0 || (s.Fuente is { } f && f.Hojas.Count > 0);

    /// <summary>
    /// Pone al dia una memoria hecha con una version anterior: quita los lugares en gris que se
    /// creaban vacios (losa maciza, viento, cadenas, contratrabes...) si siguen vacios, y deja
    /// siempre visibles las portadas de los capitulos 3, 4 y 5 y el analisis sismico.
    /// </summary>
    public static bool QuitarLugaresVacios(ProyectoMemoria p)
    {
        var quitar = new HashSet<string>
        {
            CatalogoMemoria.ClaveViento, "losa-maciza", "escalera", "muros", "trabes", "cadenas", "acero",
            CatalogoMemoria.PlacaBase, "losa-cimentacion", "zapata-corrida", "contratrabes",
        };
        var visibles = new HashSet<string>
        {
            "sismo", "regularidad", "espectro", "modos", "cortante-basal", "torsion", "desplazamientos-els",
            "desplazamientos-colapso", "cap:piso", "cap:elementos", "cap:cimentacion",
        };
        var cambio = p.Secciones.RemoveAll(s => s.Plantilla is not null && quitar.Contains(s.Plantilla) && s.Incluir && !s.Siempre
                                                && !TieneContenidoPropio(s)) > 0;

        foreach (var s in p.Secciones.Where(s => s.Plantilla is not null && visibles.Contains(s.Plantilla) && s.Incluir && !s.Siempre))
        {
            s.Siempre = true;
            cambio = true;
        }

        return cambio;
    }

    /// <summary>
    /// Quita de una memoria hecha con una version anterior los textos que CadLink ponia solo al
    /// agregar una hoja («Las zapatas corridas se diseñaron con...»), si no se cambiaron.
    /// </summary>
    public static bool QuitarTextosAutomaticos(ProyectoMemoria p)
    {
        var cambio = false;

        foreach (var s in p.Secciones)
        {
            if (s.Fuente is null || CatalogoMemoria.Buscar(s.Plantilla) is not { Texto.Length: > 0 } e)
            {
                continue;
            }

            if (s.Texto.Trim() == e.Texto.Trim())
            {
                s.Texto = string.Empty;
                cambio = true;
            }
        }

        return cambio;
    }

    /// <summary>El lugar vacio de la memoria modelo con esa clave (para llenarlo), o null.</summary>
    /// <summary>
    /// El lugar «clave» si lo tiene un libro que no es el suyo, metido ahi como hoja adicional
    /// (su libro tiene su propio lugar en otra seccion); o null.
    /// </summary>
    private static SeccionMemoria? LugarDeAdicional(ProyectoMemoria p, string? clave)
    {
        if (clave is null || p.Secciones.FirstOrDefault(s => s.Plantilla == clave && s.Fuente is { Archivo.Length: > 0 }) is not { } ocupado)
        {
            return null;
        }

        var archivo = ocupado.Fuente!.Archivo;
        var deOtro = p.Secciones.Any(s => !ReferenceEquals(s, ocupado) && s.Plantilla != clave && s.Fuente?.Archivo == archivo
                                          && CatalogoMemoria.Buscar(s.Plantilla) is { } e && e.Adicionales?.Any(a => a.Lugar == clave) == true);
        return deOtro ? ocupado : null;
    }

    /// <summary>
    /// Ronda 28: la seccion de «clave» que tiene el otro libro de ese lugar (el de antes, CatalogoMemoria.Anteriores, o el de ahora),
    /// si «archivo» es uno de los dos y la seccion tiene el otro; o null. «luego en el análisis de cargas solo debe ser una sección».
    /// </summary>
    private static SeccionMemoria? LugarDelOtroLibro(ProyectoMemoria p, string? clave, string archivo)
    {
        if (clave is null || CatalogoMemoria.Buscar(clave) is not { } actual || !CatalogoMemoria.Anteriores.Any(a => a.Clave == clave))
        {
            return null;
        }

        var esAnterior = CatalogoMemoria.AnteriorDe(clave, archivo) is not null;

        if (!esAnterior && !CatalogoMemoria.EsElLibro(archivo, actual))
        {
            return null;
        }

        return p.Secciones.FirstOrDefault(s => s.Plantilla == clave && s.Fuente is { Archivo.Length: > 0 } f
                                               && (esAnterior ? CatalogoMemoria.EsElLibro(f.Archivo, actual) : CatalogoMemoria.AnteriorDe(clave, f.Archivo) is not null));
    }

    /// <summary>
    /// Ronda 28: ¿la seccion es la del libro de antes de su lugar (1.3 con «2. ANALISIS DE CARGAS.xlsm») y la memoria ya tiene, en otra
    /// seccion incluida de ese lugar, el libro de ahora? Entonces no sale en el documento ni toma numero: el analisis de cargas es una
    /// sola seccion. Una memoria que solo trae el de antes sale como siempre.
    /// </summary>
    public static bool TapadaPorElLibroDeAhora(ProyectoMemoria p, SeccionMemoria s) =>
        s.Fuente is { Archivo.Length: > 0 } f && CatalogoMemoria.AnteriorDe(s.Plantilla, f.Archivo) is not null
        && CatalogoMemoria.Buscar(s.Plantilla) is { } actual
        && p.Secciones.Any(o => !ReferenceEquals(o, s) && o.Incluir && o.Plantilla == s.Plantilla && CatalogoMemoria.EsElLibro(o.Fuente?.Archivo, actual));

    public static SeccionMemoria? LugarLibre(ProyectoMemoria p, string? clave) =>
        clave is null ? null : p.Secciones.FirstOrDefault(s => s.Plantilla == clave && s.Fuente is null);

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
        var fuente = new FuenteExcel
        {
            Archivo = archivoRelativo,
            Hojas = hojas.Select(h => new HojaIncluida { Nombre = h }).ToList(),
        };

        // Si la memoria tiene el lugar de esta hoja vacio (3.1 para la losa maciza), se llena
        // ese lugar, con su titulo y su numero. Si ya esta lleno (una segunda trabe), va una
        // seccion nueva justo despues.
        SeccionMemoria s;
        // El lugar libre, o uno que llenó otro libro con una hoja de mas (el de sismo llena 2.3.3
        // con su MASA PARTICIPATIVA): el libro propio de ese lugar (MODOS DE VIBRACION) lo toma.
        // Ronda 28: el lugar que tiene el otro libro de ese mismo lugar (1.3 con el libro de cargas de antes y se agrega el de las
        // NTC 2023, o al reves): se cambia el libro y queda una sola seccion.
        var libre = LugarLibre(p, entrada?.Clave) ?? LugarDeAdicional(p, entrada?.Clave) ?? LugarDelOtroLibro(p, entrada?.Clave, archivoRelativo);
        var nueva = libre is null;

        if (libre is not null)
        {
            // Al agregar una hoja no se pone ningun texto: solo los calculos. Si se quiere un
            // texto, se escribe en «2. Texto».
            s = libre;
            s.Fuente = fuente;

            if (titulo is not null && titulo != entrada?.Titulo)
            {
                s.Titulo = titulo;
            }
        }
        else
        {
            s = new SeccionMemoria
            {
                Nivel = 2,
                Titulo = titulo ?? entrada?.Titulo ?? Path.GetFileNameWithoutExtension(archivoRelativo).ToUpperInvariant(),
                Plantilla = entrada?.Clave,
                Fuente = fuente,
            };

            var ultimaIgual = entrada is null ? -1 : p.Secciones.FindLastIndex(x => x.Plantilla == entrada.Clave);

            if (ultimaIgual >= 0)
            {
                s.Nivel = p.Secciones[ultimaIgual].Nivel;
                p.Secciones.Insert(ultimaIgual + Bloque(p, ultimaIgual).Count, s);
            }
            else
            {
                Insertar(p, capitulo ?? entrada?.Capitulo ?? "elementos", s);
            }
        }

        // Otras hojas del mismo libro que llenan otros lugares (acero: la PLACA BASE va en 4.5;
        // sismo: 2.3.2 a 2.3.7). «HOJA|A1:K40» lleva solo ese rango de la hoja.
        foreach (var (lugar, hojaYRango) in entrada?.Adicionales ?? Array.Empty<(string, string)>())
        {
            var inc = HojaDeCatalogo(hojaYRango);

            if (LugarLibre(p, lugar) is { } otro)
            {
                otro.Fuente = new FuenteExcel { Archivo = archivoRelativo, ComoImagen = fuente.ComoImagen, Hojas = { inc } };
            }
            else if (p.Secciones.FirstOrDefault(x => x.Plantilla == lugar && x.Fuente?.Archivo == archivoRelativo) is { } mismo)
            {
                // El mismo lugar ya tiene este libro (2.3.4 lleva el cortante X y el Y).
                if (!mismo.Fuente!.Hojas.Any(h => h.Nombre == inc.Nombre && h.Rango == inc.Rango && h.SoloSi == inc.SoloSi && h.Grafico == inc.Grafico))
                {
                    mismo.Fuente.Hojas.Add(inc);
                }
            }
            else if (nueva && !s.Fuente!.Hojas.Any(h => h.Nombre == inc.Nombre && h.Rango == inc.Rango && h.SoloSi == inc.SoloSi && h.Grafico == inc.Grafico))
            {
                // Una segunda copia del libro (otra viga de acero): todo va en su seccion nueva.
                s.Fuente.Hojas.Add(inc);
            }
        }

        return s;
    }

    /// <summary>
    /// Una hoja de las «Adicionales» del catalogo: «HOJA|RANGO|CONDICION», con el rango y la
    /// condicion opcionales; «#Gráfico 2» en lugar del rango es esa grafica de la hoja.
    /// </summary>
    public static HojaIncluida HojaDeCatalogo(string hojaYRango)
    {
        var partes = hojaYRango.Split('|', 3);
        var rango = partes.Length > 1 && partes[1].Length > 0 ? partes[1] : null;
        return new HojaIncluida
        {
            Nombre = partes[0],
            Rango = rango is not null && !rango.StartsWith('#') ? rango : null,
            Grafico = rango is not null && rango.StartsWith('#') ? rango[1..] : null,
            SoloSi = partes.Length > 2 && partes[2].Length > 0 ? partes[2] : null,
        };
    }

    /// <summary>
    /// Pone al dia, al abrir una memoria hecha con una version anterior, lo que el catalogo
    /// pone en cada lugar y que cambio despues:
    /// <list type="bullet">
    /// <item>la grafica del espectro (ER o EPR) que ahora va aparte, despues de su tabla, en
    /// los lugares que tienen esa tabla con su condicion (los llenó el catalogo);</item>
    /// <item>los rangos que el catalogo ponia antes (CatalogoMemoria.RangosAnteriores): los
    /// desplazamientos ya no llegan hasta la columna O.</item>
    /// </list>
    /// Lo que el usuario cambio (otro rango, una hoja quitada) no se toca. Devuelve si cambio algo.
    /// </summary>
    public static bool ActualizarDelCatalogo(ProyectoMemoria p)
    {
        var cambio = false;

        foreach (var s in p.Secciones.Where(x => x.Fuente is { Hojas.Count: > 0 }))
        {
            var hojas = s.Fuente!.Hojas;

            foreach (var (lugar, hoja, viejo, nuevo) in CatalogoMemoria.RangosAnteriores.Where(r => r.Lugar == s.Plantilla))
            {
                foreach (var h in hojas.Where(x => x.Nombre.Trim() == hoja.Trim() && x.Grafico is null
                                                   && string.Equals(x.Rango, viejo, StringComparison.OrdinalIgnoreCase)))
                {
                    h.Rango = nuevo;
                    cambio = true;
                }
            }

            var archivo = Path.GetFileName(s.Fuente.Archivo ?? string.Empty);

            foreach (var entrada in CatalogoMemoria.Hojas.Where(e => e.Adicionales is not null
                         && string.Equals(e.Archivo, archivo, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var (_, texto) in entrada.Adicionales!.Where(a => a.Lugar == s.Plantilla))
                {
                    var g = HojaDeCatalogo(texto);

                    if (g.Grafico is null || hojas.Any(x => x.Nombre == g.Nombre && x.SoloSi == g.SoloSi && x.Grafico is not null))
                    {
                        continue;
                    }

                    var tabla = hojas.FindIndex(x => x.Nombre == g.Nombre && x.SoloSi == g.SoloSi && x.Grafico is null);

                    if (tabla >= 0)
                    {
                        hojas.Insert(tabla + 1, g);
                        cambio = true;
                    }
                }
            }
        }

        return cambio;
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

        // Un libro del catalogo va en el lugar que le toca en su capitulo, antes de la primera seccion de
        // un libro que el catalogo pone despues (los muros antes que las trabes, como en la memoria
        // modelo: 4.1 muros, 4.2 trabes); los demas, al final del capitulo.
        p.Secciones.Insert(LugarEnElCapitulo(p, i + 1, fin, s), s);
    }

    /// <summary>
    /// Agrega un capitulo (1), seccion (2) o subseccion (3) con ese titulo DONDE ESTA LO
    /// ELEGIDO: despues de lo elegido y de lo que tenga dentro, en su mismo padre. Si lo elegido
    /// es el padre (un capitulo al agregar una seccion), va al final de ese padre. El numero lo
    /// pone la posicion, y aparece en el indice al momento («aparece siempre»).
    /// Devuelve null si no se puede (una subseccion sin seccion elegida).
    /// </summary>
    public static SeccionMemoria? AgregarTitulo(ProyectoMemoria p, SeccionMemoria? elegida, int nivel, string titulo)
    {
        nivel = Math.Clamp(nivel, 1, 3);

        if (nivel == 3 && (elegida is null || elegida.Nivel < 2))
        {
            return null;
        }

        if (nivel == 2 && !p.Secciones.Any(x => x.Nivel == 1))
        {
            nivel = 1;
        }

        var s = new SeccionMemoria { Nivel = nivel, Titulo = titulo, Siempre = true };
        var i = elegida is null ? -1 : p.Secciones.IndexOf(elegida);

        if (i < 0)
        {
            p.Secciones.Add(s);
            return s;
        }

        // El antecesor de lo elegido con nivel <= el nuevo: su hermana o su padre.
        var ancla = i;

        while (ancla > 0 && p.Secciones[ancla].Nivel > nivel)
        {
            ancla--;
        }

        p.Secciones.Insert(ancla + Bloque(p, ancla).Count, s);
        return s;
    }

    /// <summary>
    /// Sube (-1) o baja (+1) una seccion junto con sus subsecciones. Dentro de su padre se
    /// cambia con su hermana; en la orilla pasa al padre vecino (la primera seccion del
    /// capitulo 3 que sube queda como la ultima del capitulo 2), asi se puede llevar a cualquier
    /// lugar. La numeracion se recalcula sola.
    /// </summary>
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
            var j = i - 1;

            while (j >= 0 && p.Secciones[j].Nivel > s.Nivel)
            {
                j--;
            }

            if (j < 0)
            {
                return false;
            }

            if (p.Secciones[j].Nivel == s.Nivel)
            {
                p.Secciones.RemoveRange(i, bloque.Count);
                p.Secciones.InsertRange(j, bloque);
                return true;
            }

            // Arriba esta su padre (j): pasa al final del padre anterior, si lo hay y es del
            // mismo nivel que su padre.
            if (p.Secciones[j].Nivel != s.Nivel - 1)
            {
                return false;
            }

            var k = j - 1;

            while (k >= 0 && p.Secciones[k].Nivel > p.Secciones[j].Nivel)
            {
                k--;
            }

            if (k < 0 || p.Secciones[k].Nivel != p.Secciones[j].Nivel)
            {
                return false;
            }

            p.Secciones.RemoveRange(i, bloque.Count);
            p.Secciones.InsertRange(j, bloque);   // al final del bloque del padre anterior = antes de su padre
            return true;
        }

        var siguiente = i + bloque.Count;

        if (siguiente >= p.Secciones.Count)
        {
            return false;
        }

        var sig = p.Secciones[siguiente];

        if (sig.Nivel == s.Nivel)
        {
            var bloqueSig = Bloque(p, siguiente);
            p.Secciones.RemoveRange(i, bloque.Count);
            p.Secciones.InsertRange(i + bloqueSig.Count, bloque);
            return true;
        }

        // Abajo empieza el padre siguiente: pasa a ser su primera seccion.
        if (sig.Nivel != s.Nivel - 1)
        {
            return false;
        }

        p.Secciones.RemoveRange(i, bloque.Count);
        var nuevoPadre = p.Secciones.IndexOf(sig);
        p.Secciones.InsertRange(nuevoPadre + 1, bloque);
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

        // Las copias de un mismo libro en los capitulos 3, 4 y 5 son una sola seccion: la segunda trabe
        // lleva el numero de la primera (4.2) y no corre la numeracion.
        var copias = Copias(p.Secciones.Where(x => x.Incluir).ToList());

        foreach (var s in p.Secciones)
        {
            var nivel = Math.Clamp(s.Nivel, 1, 3);

            // Si un capitulo no se incluye, tampoco sus secciones.
            if (nivel <= excluidoDesde)
            {
                excluidoDesde = int.MaxValue;
            }

            if (!s.Incluir || nivel > excluidoDesde || TapadaPorElLibroDeAhora(p, s))
            {
                excluidoDesde = Math.Min(excluidoDesde, nivel);
                continue;
            }

            if (copias.TryGetValue(s, out var copia) && copia.Orden > 0 && r.TryGetValue(copia.Cabeza, out var deLaCabeza))
            {
                r[s] = deLaCabeza;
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
    public static List<SeccionMemoria> Visibles(ProyectoMemoria p) => Visibles(p, null);

    /// <summary>
    /// Las que salen, sin contar los calculos de las secciones que «sinCalculos» dice (las de un libro con los datos de
    /// ejemplo de su plantilla, ArmadorMemoria.EsDeEjemplo): una seccion que solo traia ese libro no sale ni ocupa numero;
    /// una que ademas tiene texto, figuras o «aparece siempre» sale sin esos calculos.
    /// </summary>
    public static List<SeccionMemoria> Visibles(ProyectoMemoria p, Func<SeccionMemoria, bool>? sinCalculos)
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

            if (!s.Incluir || nivel > excluidoDesde || TapadaPorElLibroDeAhora(p, s))
            {
                excluidoDesde = Math.Min(excluidoDesde, nivel);
                continue;
            }

            incluidas.Add(s);
        }

        var visibles = new List<SeccionMemoria>();

        for (var i = 0; i < incluidas.Count; i++)
        {
            var s = incluidas[i];
            var algo = TieneContenido(s, sinCalculos);

            for (var j = i + 1; !algo && j < incluidas.Count && incluidas[j].Nivel > s.Nivel; j++)
            {
                algo = TieneContenido(incluidas[j], sinCalculos);
            }

            if (algo)
            {
                visibles.Add(s);
            }
        }

        // Las copias de un mismo libro, juntas (aunque alguien haya movido una), detras de la primera.
        return Agrupar(visibles);
    }

    /// <summary>Numeracion de lo que sale en el documento.</summary>
    public static Dictionary<SeccionMemoria, string> NumerarVisibles(ProyectoMemoria p) => NumerarVisibles(p, null);

    /// <summary>Numeracion de lo que sale, sin las secciones que solo traen un libro de ejemplo (ver Visibles).</summary>
    public static Dictionary<SeccionMemoria, string> NumerarVisibles(ProyectoMemoria p, Func<SeccionMemoria, bool>? sinCalculos)
    {
        var copia = new ProyectoMemoria { Secciones = Visibles(p, sinCalculos) };
        return Numerar(copia);
    }
}
