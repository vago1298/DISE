using System.Diagnostics;
using System.Globalization;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  «AGREGAR VISTAS DEL MODELO»: 2.1.1 Y 2.2.1 CON LAS FIGURAS DEL MODELO LEIDO (RONDA 25)
//
//  «agrega un botón en CadLink en la tabla de la parte derecha del apartado de memoria de cálculo, abajo del punto 3, y que diga
//  «Agregar vistas del modelo», y agregue todo lo que te pedí». El boton (MainWindow.VistasDelModelo.cs) lee el modelo de ETABS o
//  SAP2000 y llama a Agregar, que:
//    1. guarda el modelo en la carpeta de la memoria (modelo\modelo3d.json, Vista3D/ModeloParaVistas);
//    2. pinta las cuatro vistas de 2.1.1 (VistasDelModelo: PNG) y dibuja las cuatro de 2.2.1 (IdentificacionDeElementos: EMF para el
//       Word y SVG para la vista previa), en imagenes\modelo\, con la huella del modelo en el nombre (la vista previa no se queda con
//       las de antes);
//    3. se asegura de que la memoria tenga 2.1 DATOS DE ENTRADA con 2.1.1 RENDERIZADO Y MODELO EN 3D y 2.2 DATOS DE SALIDA con 2.2.1
//       IDENTIFICACIÓN DE ELEMENTOS (los lugares de la memoria modelo, EditorMemoria.Nueva); si alguien los quito, se crean otra vez
//       en su lugar del capitulo 2;
//    4. pone las figuras en esas dos secciones como figuras de la memoria (ImagenMemoria, con su pie y su ancho: dos por hoja, como
//       en la memoria modelo): se les puede cambiar el pie, quitar o agregar otras con el panel de siempre («3. Figuras»).
//  Volver a leer el modelo reemplaza el archivo y las figuras de CadLink (las de imagenes\modelo\); lo que el usuario pego en esas
//  secciones se queda.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Pone las vistas del modelo en la memoria (ver el encabezado del archivo).</summary>
public static class VistasEnLaMemoria
{
    /// <summary>Donde van las figuras, dentro de la carpeta de la memoria.</summary>
    public static readonly string CarpetaDeFiguras = Path.Combine(ArchivoMemoria.CarpetaImagenes, ModeloParaVistas.Carpeta);

    /// <summary>Las claves de las dos secciones (las de EditorMemoria.Nueva).</summary>
    public const string Renderizado = "modelo-3d";

    public const string Identificacion = "identificacion";

    /// <summary>Lo que hizo: las figuras de cada seccion, lo que tardo y lo que no se pudo.</summary>
    public sealed record Resultado(int FigurasRender, int FigurasIdentificacion, IReadOnlyList<string> Avisos, double Segundos)
    {
        /// <summary>Los estados de carga y combinaciones que se guardaron para 2.1.2 (ronda 26), o null si no se leyeron.</summary>
        public CargasDelModelo? Cargas { get; init; }
    }

    /// <summary>¿Es una figura que puso CadLink (en imagenes\modelo\)?</summary>
    public static bool EsDeCadLink(ImagenMemoria img) =>
        img.Archivo.Replace('/', '\\').StartsWith(CarpetaDeFiguras.Replace('/', '\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Guarda el modelo, hace las figuras y llena 2.1.1 y 2.2.1 (ver el encabezado). «avance» dice en que va («Pintando la vista frontal…»).
    /// No guarda el proyecto: eso lo hace quien llama.
    /// </summary>
    public static Resultado Agregar(ProyectoMemoria p, string carpeta, ModeloParaVistas modelo, Action<string>? avance = null, CargasDelModelo? cargas = null)
    {
        ArgumentNullException.ThrowIfNull(p);
        var hechas = Hacer(carpeta, modelo, avance, cargas);
        Poner(p, hechas);
        return hechas.Resultado;
    }

    /// <summary>Las figuras hechas para 2.1.1 y 2.2.1 (Hacer), listas para ponerlas en la memoria (Poner).</summary>
    public sealed record Figuras(IReadOnlyList<ImagenMemoria> Render, IReadOnlyList<ImagenMemoria> Identificacion, Resultado Resultado);

    /// <summary>
    /// Los pasos 1 y 2 (guardar el modelo y hacer las figuras), sin tocar la memoria: la ventana lo corre en segundo plano y luego pone
    /// las figuras (Poner) en su hilo, donde vive la memoria.
    /// </summary>
    public static Figuras Hacer(string carpeta, ModeloParaVistas modelo, Action<string>? avance = null, CargasDelModelo? cargas = null)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        var reloj = Stopwatch.StartNew();
        var avisos = new List<string>();

        if (modelo.Piezas.Count == 0)
        {
            throw new ArgumentException("El modelo no trae barras, muros ni losas.", nameof(modelo));
        }

        avance?.Invoke("Guardando el modelo en la carpeta de la memoria…");
        modelo.Guardar(carpeta);

        // Ronda 26: los estados de carga y las combinaciones, junto al modelo (modelo\cargas.json), para 2.1.2.
        cargas?.Guardar(carpeta);
        var dir = Path.Combine(carpeta, CarpetaDeFiguras);
        Directory.CreateDirectory(dir);

        // Las figuras de antes (otra lectura del modelo) se borran: solo las de CadLink, por su nombre.
        foreach (var viejo in Directory.GetFiles(dir).Where(f => Path.GetFileName(f).StartsWith("vista-", StringComparison.OrdinalIgnoreCase)
                                                                 || Path.GetFileName(f).StartsWith("secciones-", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                File.Delete(viejo);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                avisos.Add($"No se pudo borrar «{Path.GetFileName(viejo)}»: {ex.Message}");
            }
        }

        var huella = modelo.Huella;
        var render = new List<ImagenMemoria>();

        foreach (var v in VistasDelModelo.Todas)
        {
            avance?.Invoke($"Pintando la {VistasDelModelo.Pie(v).Split(" de la ")[0].ToLowerInvariant()} ({render.Count + 1} de 4)…");

            try
            {
                var pintada = VistasDelModelo.Pintar(modelo, v);
                var nombre = $"{VistasDelModelo.Nombre(v)}-{huella}.png";
                File.WriteAllBytes(Path.Combine(dir, nombre), pintada.Png());
                // Ronda 26: recortada al edificio y del ancho en que caben dos con su pie en una hoja (DosPorHoja).
                render.Add(new ImagenMemoria { Archivo = Path.Combine(CarpetaDeFiguras, nombre).Replace('/', '\\'), Pie = VistasDelModelo.Pie(v), AnchoPt = pintada.AnchoEnLaMemoria(VistasDelModelo.Pie(v)) });
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                avisos.Add($"La {VistasDelModelo.Nombre(v)} no se pudo hacer: {ex.Message}");
            }
        }

        var identificacion = new List<ImagenMemoria>();

        foreach (var que in new[] { IdentificacionDeElementos.Que.MurosYLosas, IdentificacionDeElementos.Que.Barras })
        {
            for (var lado = 0; lado < IdentificacionDeElementos.Lados.Count; lado++)
            {
                avance?.Invoke($"Dibujando {(que == IdentificacionDeElementos.Que.MurosYLosas ? "los muros y las losas" : "las barras")} con sus secciones ({identificacion.Count + 1} de 4)…");

                try
                {
                    if (IdentificacionDeElementos.Dibujar(modelo, que, lado) is not { } f)
                    {
                        if (lado == 0)
                        {
                            avisos.Add(que == IdentificacionDeElementos.Que.MurosYLosas ? "El modelo no tiene muros ni losas: 2.2.1 va sin su figura de muros y losas."
                                : "El modelo no tiene barras: 2.2.1 va sin su figura de castillos, cadenas, columnas y vigas.");
                        }

                        continue;
                    }

                    var nombre = $"{IdentificacionDeElementos.Nombre(que, lado)}-{huella}";
                    var pie = IdentificacionDeElementos.Pie(que, lado);
                    File.WriteAllBytes(Path.Combine(dir, nombre + ".emf"), IdentificacionDeElementos.Emf(f, pie));
                    File.WriteAllText(Path.Combine(dir, nombre + ".svg"), IdentificacionDeElementos.Svg(f), new System.Text.UTF8Encoding(false));
                    identificacion.Add(new ImagenMemoria
                    {
                        Archivo = Path.Combine(CarpetaDeFiguras, nombre + ".emf").Replace('/', '\\'), Pie = pie,
                        AnchoPt = Math.Min(IdentificacionDeElementos.AnchoEnLaMemoriaPt, DosPorHoja.AnchoPt(f.Escena.Ancho, f.Escena.Alto, pie)),
                    });
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    avisos.Add($"La figura «{IdentificacionDeElementos.Pie(que, lado)}» no se pudo hacer: {ex.Message}");
                }
            }
        }

        var resultado = new Resultado(render.Count, identificacion.Count, avisos, reloj.Elapsed.TotalSeconds)
        {
            Cargas = cargas,
        };
        return new Figuras(render, identificacion, resultado);
    }

    /// <summary>Los pasos 3 y 4: 2.1.1 y 2.2.1 en su lugar (se crean si faltan) con sus figuras nuevas.</summary>
    public static void Poner(ProyectoMemoria p, Figuras hechas)
    {
        ArgumentNullException.ThrowIfNull(p);
        ArgumentNullException.ThrowIfNull(hechas);
        var (s211, s221) = Secciones(p);
        Poner(s211, hechas.Render.ToList());
        Poner(s221, hechas.Identificacion.ToList());

        // Ronda 26: 2.1.2 sale con las tablas de los estados de carga (se crea si falta).
        if (hechas.Resultado.Cargas is not null)
        {
            SeccionDeCargas(p).Incluir = true;
        }
    }

    /// <summary>Las figuras de CadLink de la seccion, cambiadas por las nuevas en el mismo lugar (las demas se quedan).</summary>
    private static void Poner(SeccionMemoria s, List<ImagenMemoria> nuevas)
    {
        var donde = s.Imagenes.FindIndex(EsDeCadLink);
        s.Imagenes.RemoveAll(EsDeCadLink);
        s.Imagenes.InsertRange(donde < 0 ? s.Imagenes.Count : Math.Min(donde, s.Imagenes.Count), nuevas);
        s.Incluir = true;
    }

    /// <summary>
    /// 2.1.1 y 2.2.1 de la memoria, con sus secciones 2.1 y 2.2; las que falten se crean en su lugar del capitulo 2 (como en
    /// EditorMemoria.Nueva): 2.1 al principio del capitulo, 2.2 despues de 2.1 y lo suyo.
    /// </summary>
    public static (SeccionMemoria Renderizado, SeccionMemoria Identificacion) Secciones(ProyectoMemoria p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var cap = p.Secciones.FindIndex(x => x.Nivel == 1 && x.Plantilla == CatalogoMemoria.PrefijoCapitulo + "analisis");

        if (cap < 0)
        {
            // Sin el capitulo 2: se crea en su lugar (EditorMemoria.Insertar lo pone antes del capitulo 3).
            var provisional = new SeccionMemoria { Nivel = 2, Titulo = "DATOS DE ENTRADA", Plantilla = "datos-entrada", Siempre = true };
            EditorMemoria.Insertar(p, "analisis", provisional);
            cap = p.Secciones.FindIndex(x => x.Nivel == 1 && x.Plantilla == CatalogoMemoria.PrefijoCapitulo + "analisis");
        }

        int FinDelBloque(int i) => i + EditorMemoria.Bloque(p, i).Count;

        var entrada = p.Secciones.FindIndex(x => x.Plantilla == "datos-entrada");

        if (entrada < 0)
        {
            entrada = cap + 1;
            p.Secciones.Insert(entrada, new SeccionMemoria { Nivel = 2, Titulo = "DATOS DE ENTRADA", Plantilla = "datos-entrada", Siempre = true });
        }

        var s211 = p.Secciones.FirstOrDefault(x => x.Plantilla == Renderizado);

        if (s211 is null)
        {
            s211 = new SeccionMemoria { Nivel = 3, Titulo = "RENDERIZADO Y MODELO EN 3D", Plantilla = Renderizado, Siempre = true };
            p.Secciones.Insert(entrada + 1, s211);
        }

        var salida = p.Secciones.FindIndex(x => x.Plantilla == "datos-salida");

        if (salida < 0)
        {
            salida = FinDelBloque(p.Secciones.FindIndex(x => x.Plantilla == "datos-entrada"));
            p.Secciones.Insert(salida, new SeccionMemoria { Nivel = 2, Titulo = "DATOS DE SALIDA", Plantilla = "datos-salida", Siempre = true });
        }

        var s221 = p.Secciones.FirstOrDefault(x => x.Plantilla == Identificacion);

        if (s221 is null)
        {
            s221 = new SeccionMemoria { Nivel = 3, Titulo = "IDENTIFICACIÓN DE ELEMENTOS", Plantilla = Identificacion, Siempre = true };
            p.Secciones.Insert(p.Secciones.FindIndex(x => x.Plantilla == "datos-salida") + 1, s221);
        }

        return (s211, s221);
    }

    /// <summary>2.1.2 ESTADOS DE CARGA Y COMBINACIONES, despues de 2.1.1 (se crea ahi si falta).</summary>
    public static SeccionMemoria SeccionDeCargas(ProyectoMemoria p)
    {
        ArgumentNullException.ThrowIfNull(p);

        if (p.Secciones.FirstOrDefault(x => x.Plantilla == EstadosDeCargaEnLaMemoria.Seccion) is { } ya)
        {
            return ya;
        }

        var (s211, _) = Secciones(p);
        var s212 = new SeccionMemoria { Nivel = 3, Titulo = "ESTADOS DE CARGA Y COMBINACIONES", Plantilla = EstadosDeCargaEnLaMemoria.Seccion, Siempre = true };
        var i = p.Secciones.IndexOf(s211);
        p.Secciones.Insert(i + EditorMemoria.Bloque(p, i).Count, s212);
        return s212;
    }

    /// <summary>Lo que dice la linea de estado al acabar.</summary>
    public static string Mensaje(ModeloParaVistas m, Resultado r) =>
        string.Create(CultureInfo.InvariantCulture, $"Vistas del modelo de {m.Programa} ({m.Resumen()}): {r.FigurasRender} en 2.1.1 y {r.FigurasIdentificacion} en 2.2.1")
        + (r.Cargas is { } c ? $"; en 2.1.2, {c.Resumen()}" : string.Empty)
        + string.Create(CultureInfo.InvariantCulture, $"; en {r.Segundos:0.0} s.")
        + (r.Avisos.Count > 0 ? " " + string.Join(" ", r.Avisos) : string.Empty);
}
