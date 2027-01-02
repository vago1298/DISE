using System.Globalization;
using System.Text;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  EL INVENTARIO: CADA BOTON DE CADA LIBRO, ¿LO CORRE CADLINK COMPLETO SIN EXCEL?
//
//  Lo que pidio el usuario: «todas las macros que vengan de Excel y se agreguen a CadLink se deben
//  adecuar para que solo se ejecuten directamente en CadLink, sin abrir pestañas de Excel».
//
//  Para cada libro de Plantillas/Hojas (sobre una copia) y cada boton de cada hoja (los del libro y los
//  que CadLink le agrega en memoria, BotonesMacro.Leer), en el orden de la hoja:
//    1. MacrosDelLibro.Revisar: lo que CadLink ve en el codigo antes de correr (null = nada que le falte);
//    2. Correr, con el ETABS de prueba (un modelo de tres pisos) y los cuadros contestados como lo haria
//       el usuario que sigue adelante (Sí / Aceptar; en un InputBox, lo que propone la macro), con un
//       reloj de 60 s por boton.
//  Un boton esta bien si Revisar no encuentra nada y la corrida no termina en NoSoportada: «ConError»
//  es un error de VBA que tambien daria Excel con ese modelo (lo dice el renglon), no algo que le falte
//  a CadLink. La tabla sale en la consola y en $TMPDIR/prueba-macros-etabs/inventario.md.
//
//  Modo aparte (dotnet run -- inventario [parte del nombre del libro]); en la prueba completa, la parte
//  «inventario» comprueba que ningun boton se quede sin correr en CadLink.
// ============================================================================

internal static class Inventario
{
    public sealed record Renglon(string Libro, string Hoja, string Boton, string Macro, string? Revision, EstadoMacro? Estado, string? Mensaje, string? Donde, double Segundos,
        long Pasos = 0, string? UltimoCuadro = null)
    {
        /// <summary>CadLink lo corre completo, sin Excel (o lo hace su vista: los de la animacion de modos).</summary>
        public bool EnCadLink => Vista || (Revision is null && Estado is not null and not EstadoMacro.NoSoportada);

        /// <summary>Lo hace la vista de CadLink, sin correr la macro (MacrosDelLibro.LaHaceLaVista).</summary>
        public bool Vista { get; init; }
    }

    /// <summary>
    /// El modelo de prueba de todos los botones: tres pisos con sus masas, en t-m. Con <paramref name="pisos"/> distinto de 3
    /// (Pisos.cs: 7, 10, 15...), los mismos tres de abajo y los demas de 2.9 m, con la masa de la azotea arriba.
    /// </summary>
    internal static void ModeloDePrueba(int pisos = 3)
    {
        Simulador.Reiniciar();
        // Con los nombres que pone ETABS (Story1, Story2...): «FUERZA CORTANTE» del libro de sismo los necesita (CLng(Replace(piso, "Story", ""))).
        Simulador.Pisos.Add(("Story1", 3.2, 3.2));
        Simulador.Masas["Story1"] = 12.5;

        for (var i = 2; i <= pisos; i++)
        {
            var nombre = "Story" + i.ToString(CultureInfo.InvariantCulture);
            Simulador.Pisos.Add((nombre, Math.Round(3.2 + (2.9 * (i - 1)), 6), 2.9));
            Simulador.Masas[nombre] = i == pisos ? 6.25 : 11.0;
        }
        Simulador.Unidades = eUnits.Ton_m_C;

        // Analizado (con resultados), con los casos y tablas del libro de sismo (EtabsFalso/Sismo.cs) y dos nudos
        // por piso con sus desplazamientos.
        Simulador.Bloqueado = true;
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeAcero.Reiniciar();
        ModeloFalsoSismico.Activo = true;

        foreach (var c in ModeloFalsoSismico.CasosSismicos)
        {
            ModeloFalsoDeFuerzas.Casos.Add((c, c.Contains("DIN") ? eLoadCaseType.ResponseSpectrum : eLoadCaseType.LinearStatic, 4));
        }

        ModeloFalsoDeFuerzas.Casos.Add(("Modal", eLoadCaseType.Modal, 4));
        ModeloFalsoDeFuerzas.Combinaciones.Add(("WO SISMO", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "Dead", 1.0) }));
        var k = 1;

        foreach (var (piso, elev, _) in Simulador.Pisos)
        {
            foreach (var (x, y) in new[] { (0.0, 0.0), (12.0, 8.1) })
            {
                var n = (k++).ToString(CultureInfo.InvariantCulture);
                ModeloFalsoDeFuerzas.Puntos[n] = (x, y, elev);
                ModeloFalsoDeFuerzas.PisoDeNudo[n] = piso;

                foreach (var c in ModeloFalsoSismico.CasosSismicos)
                {
                    ModeloFalsoDeAcero.Desplazamientos.Add(new ModeloFalsoDeAcero.Desplazamiento(n, c, "Max", 0.004 * elev, 0.0035 * elev, 0));
                }
            }
        }
    }

    public static List<Renglon> Hacer(string hojas, string salida, string? filtro, TextWriter? consola = null)
    {
        var res = new List<Renglon>();
        var carpeta = Path.Combine(salida, "inventario");
        Directory.CreateDirectory(carpeta);
        Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify));

        foreach (var plantilla in Directory.GetFiles(hojas).Where(f => f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(f => f, StringComparer.Ordinal))
        {
            var libro = Path.GetFileName(plantilla);

            if (filtro is not null && !libro.Contains(filtro, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var botones = BotonesMacro.Leer(plantilla);

            if (botones.Count == 0)
            {
                continue;
            }

            var copia = Path.Combine(carpeta, libro);
            File.Copy(plantilla, copia, overwrite: true);
            var calc = LibroCalculo.Abrir(copia);
            var fmt = LibroConFormato.Abrir(copia);
            var macros = MacrosDelLibro.Leer(copia);
            ModeloDePrueba();

            foreach (var (hoja, lista) in botones.OrderBy(kv => fmt.Hojas.ToList().FindIndex(h => h.Nombre == kv.Key)))
            {
                foreach (var b in lista.OrderBy(b => b.Fila1).ThenBy(b => b.Columna1))
                {
                    var texto = b.Texto.Replace('\n', ' ').Replace('\r', ' ').Trim();

                    // Los de dibujar, animar y girar del libro de modos los hace la animacion de la hoja (no van a la macro).
                    if (MacrosDelLibro.LaHaceLaVista(b.Nombre))
                    {
                        res.Add(new Renglon(libro, hoja, texto.Length == 0 ? b.Nombre : texto, b.Nombre, null, null, "lo hace la animación de modos de CadLink (ModosHtml), sin correr la macro", null, 0) { Vista = true });
                        consola?.WriteLine($"  SÍ  {libro} · {hoja} · «{texto}» ({b.Nombre}): lo hace la animación de modos de CadLink");
                        continue;
                    }

                    var revision = macros.Revisar(b.Nombre);
                    ResultadoMacro? r = null;

                    // Lo que Revisar no deja (antes, el boton se mandaba a Excel) tambien se corre: asi se ve
                    // si de verdad le falta algo a CadLink o si Revisar era de mas.
                    using var reloj = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                    var host = new AnfitrionDeInventario();

                    try
                    {
                        r = macros.Correr(b.Nombre, calc, fmt, copia, host, hoja, (b.Fila1, b.Columna1), reloj.Token);
                    }
                    catch (InvalidOperationException e)
                    {
                        r = new ResultadoMacro(EstadoMacro.ConError, e.Message, null, TimeSpan.Zero, 0);
                    }

                    var renglon = new Renglon(libro, hoja, texto.Length == 0 ? b.Nombre : texto, b.Nombre, revision, r?.Estado, r?.Mensaje, r?.Donde, r?.Tiempo.TotalSeconds ?? 0,
                        r?.Pasos ?? 0, host.Mensajes.LastOrDefault());
                    res.Add(renglon);
                    consola?.WriteLine($"  {(renglon.EnCadLink ? "SÍ " : "NO ")} {libro} · {hoja} · «{renglon.Boton}» ({b.Nombre}): " +
                                       $"{(revision is null ? "revisión limpia" : "revisión: " + revision)}; corrida: {r?.Estado} ({r?.Pasos} pasos, {host.Mensajes.Count} cuadros) {Corto(r?.Mensaje)} {r?.Donde}" +
                                       (host.Mensajes.Count > 0 ? " · último cuadro: " + Corto(host.Mensajes[^1]) : string.Empty));
                }
            }
        }

        File.WriteAllText(Path.Combine(salida, "inventario.md"), Tabla(res));
        return res;
    }

    private static string Corto(string? s) => s is null ? string.Empty : "«" + (s.Length > 160 ? s[..160] + "…" : s).Replace('\n', ' ').Replace('\r', ' ') + "»";

    /// <summary>La tabla del reporte (Markdown).</summary>
    public static string Tabla(IEnumerable<Renglon> renglones)
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Libro | Hoja | Botón (macro) | ¿En CadLink? | Revisión | Corrida |");
        sb.AppendLine("|---|---|---|---|---|---|");

        foreach (var r in renglones)
        {
            sb.AppendLine($"| {r.Libro} | {r.Hoja} | {r.Boton.Replace("|", "/")} ({r.Macro}) | {(r.EnCadLink ? "sí" : "**no**")} | {(r.Revision ?? "—").Replace("|", "/")} | " +
                          $"{(r.Vista ? "vista de CadLink" : r.Estado?.ToString())}{(r.Mensaje is null ? string.Empty : ": " + Corto(r.Mensaje).Replace("|", "/"))}{(string.IsNullOrEmpty(r.Donde) ? string.Empty : " (" + r.Donde + ")")} |");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Para la prueba completa: todos los botones de todos los libros corren en CadLink (los que dan un error
    /// de VBA con el modelo de prueba se dicen, pero no fallan: Excel daria el mismo error).
    /// </summary>
    public static void Todo(string hojas, string salida, Action<string, bool, string> check)
    {
        var res = Hacer(hojas, salida, null);

        foreach (var g in res.GroupBy(r => r.Libro))
        {
            var no = g.Where(r => !r.EnCadLink).ToList();
            check($"[inventario] {g.Key}: los {g.Count()} botones corren en CadLink sin Excel", no.Count == 0,
                string.Join("; ", no.Select(r => $"«{r.Boton}» ({r.Macro}): {r.Revision ?? Corto(r.Mensaje)} {r.Donde}")));
        }
    }

    /// <summary>Los cuadros, contestados como el usuario que sigue adelante; ETABS por ObjetosCsi, como en la app.</summary>
    private sealed class AnfitrionDeInventario : IAnfitrionVba
    {
        public List<string> Mensajes { get; } = new();

        public int Mensaje(string texto, int botones, string titulo)
        {
            Mensajes.Add(texto);
            return (botones & 7) is 3 or 4 ? 6 : 1;
        }

        public string? Pedir(string texto, string titulo, string porOmision) => porOmision;

        public void Estado(string? texto)
        {
        }

        public void Anotar(string linea)
        {
        }

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => ObjetosCsi.Crear(clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public ObjetoExterno? Obtener(string? ruta, string? clase) => ObjetosCsi.Obtener(ruta, clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public Type? Tipo(string nombre) => ObjetosCsi.Tipo(nombre);

        public IEnumerable<Type> QuienDeclara(string miembro) => ObjetosCsi.QuienDeclara(miembro);

        public void AlTerminar() => ObjetosCsi.AlTerminarLaMacro(_ => { });
    }
}
