using System.Diagnostics;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LOS BOTONES DE UN LIBRO, CORRIDOS POR CADLINK
//
//  Lee las macros del libro una vez (ProyectoVba + Analizador), dice si un boton se puede correr
//  en CadLink (Revisar: recorre todo lo que llama la macro y busca lo que CadLink todavia no
//  hace: formas dibujadas, otros programas de Office; dice donde) y lo corre (Correr) en un hilo
//  con pila grande, sobre el mismo calculo que la app (LibroCalculo), con ETABS por su API. Ningun
//  boton se manda a Excel: lo que CadLink no hace todavia se le dice al usuario.
//
//  El interprete se queda vivo entre un boton y otro, como Excel con el libro abierto: lo que
//  una macro deja en una variable del modulo (la conexion con ETABS de «Conectar Etabs») lo
//  encuentra la siguiente.
//
//  A algunos libros CadLink les suma, solo en memoria, un modulo suyo con botones que el libro no
//  trae (MacrosDeCadLink: «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» en TRABES, «Extraer modos de
//  SAP2000» en MODOS DE VIBRACION, «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» en MUROS DE CONCRETO
//  ARMADO, un .xlsx sin proyecto de VBA: ahi son sus unicas macros). Se lee, se revisa y se corre
//  igual que los del libro; en el archivo no se escribe nunca.
//
//  Al terminar cada macro, en su hilo, el anfitrion deja como estaba lo que CadLink cuida aunque la
//  macro no (IAnfitrionVba.AlTerminar: las unidades de ETABS y SAP2000). Y si un boton de CadLink
//  junto los cuadros de las macros del libro que llamo para ponerlos en el suyo (Interprete.Juntar,
//  el «LEER TODO DE ETABS» de Rev. Muros.Mampo), los que no alcanzo a recoger salen entonces.
// ============================================================================

public enum EstadoMacro
{
    /// <summary>La macro termino (o hizo Exit Sub / End).</summary>
    Terminada,

    /// <summary>La macro se detuvo con un error que no atendio (como el cuadro de «Depurar» de Excel).</summary>
    ConError,

    /// <summary>Usa algo que CadLink todavia no hace: la macro se detiene ahi y CadLink dice que (no se manda a Excel).</summary>
    NoSoportada,

    /// <summary>El usuario la detuvo.</summary>
    Detenida,
}

public sealed record ResultadoMacro(EstadoMacro Estado, string? Mensaje, string? Donde, TimeSpan Tiempo, long Pasos);

public sealed class MacrosDelLibro
{
    private readonly List<ModuloVba> _modulos = new();
    private readonly List<string> _errores = new();
    private Interprete? _interprete;

    // Todas las macros del libro corren en UN hilo (con pila grande), como en Excel: lo que deja una
    // macro en una variable del modulo (la conexion con ETABS de «Conectar Etabs») lo encuentra la
    // siguiente. El hilo es MTA, no STA. Un STA tiene que atender sus mensajes para que otros hilos usen
    // sus objetos COM, y este no lo hace mientras corre la macro. En un MTA, los objetos de ETABS y
    // SAP2000 (procesos aparte) que recibe la macro se pueden usar desde cualquier hilo MTA: asi cada
    // llamada al programa va en otro hilo, con reloj, y si el programa no contesta la macro deja de
    // esperarla (EsperaDeOtroPrograma), en lugar de quedarse aqui para siempre.
    private readonly System.Collections.Concurrent.BlockingCollection<Action> _trabajo = new();
    private Thread? _hilo;

    private void EnSuHilo(Action trabajo)
    {
        if (_hilo is null)
        {
            _hilo = new Thread(() =>
            {
                foreach (var t in _trabajo.GetConsumingEnumerable())
                {
                    t();
                }
            }, 512 * 1024 * 1024)
            {
                IsBackground = true,
                Name = "Macros de " + string.Join(",", _modulos.Take(1).Select(m => m.Nombre)),
            };

            if (OperatingSystem.IsWindows())
            {
                _hilo.SetApartmentState(ApartmentState.MTA);
            }

            _hilo.Start();
        }

        using var listo = new ManualResetEventSlim();
        Exception? error = null;
        _trabajo.Add(() =>
        {
            try
            {
                trabajo();
            }
            catch (Exception e)
            {
                error = e;
            }
            finally
            {
                listo.Set();
            }
        });
        listo.Wait();

        if (error is not null)
        {
            throw new InvalidOperationException("La macro falló dentro de CadLink: " + error.Message, error);
        }
    }

    private MacrosDelLibro(FuentesDelLibro fuentes)
    {
        Fuentes = fuentes;

        // Los del libro y, despues, los que CadLink le agrega a ese libro solo aqui, en memoria
        // (MacrosDeCadLink: los botones de CadLink de la hoja ETABS de TRABES), marcados como de
        // CadLink. Fuentes sigue siendo lo que hay en el archivo.
        var todos = fuentes.Modulos.Select(m => (Fuente: m, DeCadLink: false))
            .Concat(MacrosDeCadLink.Modulos(fuentes).Select(m => (Fuente: m, DeCadLink: true)));

        foreach (var (m, deCadLink) in todos)
        {
            try
            {
                var modulo = Analizador.Leer(m.Nombre, m.Codigo, m.EsDocumento);
                modulo.DeCadLink = deCadLink;
                _modulos.Add(modulo);
            }
            catch (ErrorDeSintaxis e)
            {
                _errores.Add($"{m.Nombre}: {e.Message}");
            }
        }
    }

    public FuentesDelLibro Fuentes { get; }

    /// <summary>
    /// Como va la macro de boton que corre (o la ultima): lo lee la App con su reloj para la barra de estado, sin que la macro le
    /// pida nada a la ventana (ProgresoDeMacro).
    /// </summary>
    public ProgresoDeMacro Progreso { get; private set; } = ProgresoDeMacro.Ninguno;

    public IReadOnlyList<ModuloVba> Modulos => _modulos;

    /// <summary>Los modulos que no se entendieron (sus macros no se pueden correr; CadLink dice por que).</summary>
    public IReadOnlyList<string> Errores => _errores;

    public static MacrosDelLibro Leer(string ruta) => new(ProyectoVba.Leer(ruta));

    public static MacrosDelLibro Leer(Stream libro) => new(ProyectoVba.Leer(libro));

    /// <summary>
    /// Los botones que CadLink hace con su vista y no con la macro: los de dibujar, animar y girar del libro de
    /// modos (ModDibujo) los mueve la animacion de la hoja MODOS (Salida/ModosHtml), sin Excel.
    /// </summary>
    public static bool LaHaceLaVista(string macro) => Salida.ModosHtml.Accion(macro) is not null;

    /// <summary>Si el modulo de una hoja tiene ese evento (Worksheet_Change).</summary>
    public bool TieneEvento(string codigoDeHoja, string evento) =>
        _modulos.Any(m => m.EsDocumento && string.Equals(m.Nombre, codigoDeHoja, StringComparison.OrdinalIgnoreCase) && m.Procedimientos.ContainsKey(evento));

    // ------------------------------------------------------------------ revisar

    private static readonly Dictionary<string, string> MiembrosDeExcel = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Shapes"] = "formas dibujadas en la hoja (Shapes)",
        ["Charts"] = "gráficas de Excel (Charts)",
        ["ActiveChart"] = "gráficas de Excel (ActiveChart)",
        ["AddChart"] = "gráficas de Excel (AddChart)",
        ["AddChart2"] = "gráficas de Excel (AddChart2)",
        ["Pictures"] = "imágenes de la hoja (Pictures)",
        ["OLEObjects"] = "controles de la hoja (OLEObjects)",
    };

    /// <summary>
    /// Si la macro de un boton se puede correr en CadLink: null si si; si no, el motivo («usa
    /// gráficas de Excel (ChartObjects)»). Se revisa todo lo que la macro llama.
    /// </summary>
    public string? Revisar(string referencia)
    {
        var it = new Interprete(_modulos, new AnfitrionMudo());
        var p = it.Buscar(referencia);

        if (p is null)
        {
            return _errores.Count > 0
                ? "CadLink no entendió una parte de las macros de este libro: " + _errores[0]
                : $"no se encontró la macro «{referencia}» en el libro";
        }

        _dondeRevisado = null;
        var vistos = new HashSet<Procedimiento>();
        var pendientes = new Stack<Procedimiento>();
        pendientes.Push(p);
        string? motivo = null;

        while (pendientes.Count > 0 && motivo is null)
        {
            var proc = pendientes.Pop();

            if (!vistos.Add(proc))
            {
                continue;
            }

            Recorrer(proc.Cuerpo, proc, it, pendientes, ref motivo);
        }

        // Donde: el procedimiento y el renglon de la instruccion, como lo dice la corrida (Interprete.Donde).
        return motivo is null ? null : motivo + (_dondeRevisado is { } d ? $" (en {d.Proc.Modulo.Nombre}.{d.Proc.Nombre}, renglón {d.Renglon})" : string.Empty);
    }

    private (Procedimiento Proc, int Renglon)? _dondeRevisado;

    private void Recorrer(List<Instr> bloque, Procedimiento proc, Interprete it, Stack<Procedimiento> pendientes, ref string? motivo)
    {
        foreach (var ins in bloque)
        {
            if (motivo is not null)
            {
                return;
            }

            _dondeRevisado = (proc, ins.Renglon);

            switch (ins)
            {
                case SReanudar { Etiqueta: null }:
                    motivo = "«Resume» o «Resume Next» dentro de un manejador de errores";
                    return;
                case SSi s:
                    foreach (var (c, cuerpo) in s.Ramas)
                    {
                        Expresion(c, proc, it, pendientes, ref motivo);
                        Recorrer(cuerpo, proc, it, pendientes, ref motivo);
                    }

                    if (s.Sino is not null)
                    {
                        Recorrer(s.Sino, proc, it, pendientes, ref motivo);
                    }

                    break;
                case SSeleccionar s:
                    Expresion(s.Valor, proc, it, pendientes, ref motivo);

                    foreach (var (_, cuerpo) in s.Casos)
                    {
                        Recorrer(cuerpo, proc, it, pendientes, ref motivo);
                    }

                    if (s.Sino is not null)
                    {
                        Recorrer(s.Sino, proc, it, pendientes, ref motivo);
                    }

                    break;
                case SPara s:
                    Expresion(s.Desde, proc, it, pendientes, ref motivo);
                    Expresion(s.Hasta, proc, it, pendientes, ref motivo);
                    Recorrer(s.Cuerpo, proc, it, pendientes, ref motivo);
                    break;
                case SParaCada s:
                    Expresion(s.Coleccion, proc, it, pendientes, ref motivo);
                    Recorrer(s.Cuerpo, proc, it, pendientes, ref motivo);
                    break;
                case SHacer s:
                    if (s.CondicionAntes is not null)
                    {
                        Expresion(s.CondicionAntes, proc, it, pendientes, ref motivo);
                    }

                    if (s.CondicionDespues is not null)
                    {
                        Expresion(s.CondicionDespues, proc, it, pendientes, ref motivo);
                    }

                    Recorrer(s.Cuerpo, proc, it, pendientes, ref motivo);
                    break;
                case SCon s:
                    Expresion(s.Objeto, proc, it, pendientes, ref motivo);
                    Recorrer(s.Cuerpo, proc, it, pendientes, ref motivo);
                    break;
                case SAsignar s:
                    Expresion(s.Destino, proc, it, pendientes, ref motivo);
                    Expresion(s.Valor, proc, it, pendientes, ref motivo);
                    break;
                case SLlamar s:
                    Expresion(s.Objetivo, proc, it, pendientes, ref motivo);
                    Llamado(s.Objetivo, s.Args, proc, it, pendientes, ref motivo);

                    foreach (var a in s.Args)
                    {
                        if (a.Valor is not null)
                        {
                            Expresion(a.Valor, proc, it, pendientes, ref motivo);
                        }
                    }

                    break;
            }
        }
    }

    private void Expresion(Expr e, Procedimiento proc, Interprete it, Stack<Procedimiento> pendientes, ref string? motivo)
    {
        if (motivo is not null)
        {
            return;
        }

        switch (e)
        {
            case EMiembro mb:
                if (MiembrosDeExcel.TryGetValue(mb.Nombre, out var m))
                {
                    motivo = "usa " + m;
                    return;
                }

                if (mb.Objeto is not null)
                {
                    Expresion(mb.Objeto, proc, it, pendientes, ref motivo);
                }

                // «Módulo7.Macro1»: el procedimiento de ese modulo.
                if (mb.Objeto is ENombre nm && _modulos.FirstOrDefault(x => string.Equals(x.Nombre, nm.Nombre, StringComparison.OrdinalIgnoreCase)) is { } mod
                    && mod.Procedimientos.TryGetValue(mb.Nombre, out var pm))
                {
                    pendientes.Push(pm);
                }

                break;
            case EIndice ix:
                Expresion(ix.Objeto, proc, it, pendientes, ref motivo);
                Llamado(ix.Objeto, ix.Args, proc, it, pendientes, ref motivo);

                foreach (var a in ix.Args)
                {
                    if (a.Valor is not null)
                    {
                        Expresion(a.Valor, proc, it, pendientes, ref motivo);
                    }
                }

                break;
            case ENombre n:
                if (Procedimiento(n.Nombre, proc) is { } p)
                {
                    pendientes.Push(p);
                }

                break;
            case EBinaria b:
                Expresion(b.A, proc, it, pendientes, ref motivo);
                Expresion(b.B, proc, it, pendientes, ref motivo);
                break;
            case EUnaria u:
                Expresion(u.A, proc, it, pendientes, ref motivo);
                break;
            case EParentesis pa:
                Expresion(pa.A, proc, it, pendientes, ref motivo);
                break;
            case ETipoDe t:
                Expresion(t.A, proc, it, pendientes, ref motivo);
                break;
        }
    }

    /// <summary>Las llamadas que se ven en el codigo: CreateObject("Word.Application"), Application.Run "Macro".</summary>
    private void Llamado(Expr objetivo, List<ArgDeLlamada> args, Procedimiento proc, Interprete it, Stack<Procedimiento> pendientes, ref string? motivo)
    {
        var nombre = objetivo switch
        {
            ENombre n => n.Nombre,
            EMiembro mb => mb.Nombre,
            _ => null,
        };

        if (nombre is null || args.Count == 0 || args[0].Valor is not ELiteral { Valor: string texto })
        {
            return;
        }

        if (nombre.Equals("CreateObject", StringComparison.OrdinalIgnoreCase) || nombre.Equals("GetObject", StringComparison.OrdinalIgnoreCase))
        {
            var clase = nombre.Equals("GetObject", StringComparison.OrdinalIgnoreCase) && args.Count > 1 && args[1].Valor is ELiteral { Valor: string c2 } ? c2 : texto;

            // Word.Application lo hace CadLink (WordDeCadLink.cs); los demas programas de Office no.
            if ((clase.StartsWith("Word.", StringComparison.OrdinalIgnoreCase) && !clase.Equals("Word.Application", StringComparison.OrdinalIgnoreCase))
                || clase.StartsWith("PowerPoint.", StringComparison.OrdinalIgnoreCase) || clase.StartsWith("Excel.", StringComparison.OrdinalIgnoreCase))
            {
                motivo = $"abre otro programa de Office ({clase})";
            }

            return;
        }

        if (nombre.Equals("Run", StringComparison.OrdinalIgnoreCase) && it.Buscar(texto) is { } p)
        {
            pendientes.Push(p);
        }
    }

    private Procedimiento? Procedimiento(string nombre, Procedimiento desde)
    {
        if (desde.Modulo.Procedimientos.TryGetValue(nombre, out var p))
        {
            return p;
        }

        foreach (var m in _modulos)
        {
            if (!m.EsDocumento && m.Procedimientos.TryGetValue(nombre, out p) && p.Publico)
            {
                return p;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ correr

    /// <summary>
    /// Corre una macro sobre el calculo del libro. «formato» es el libro como esta en el archivo
    /// (sus estilos, anchos, combinadas); «ruta» el archivo (para leer lo que haga falta de el).
    /// Bloquea hasta que la macro termina (llamarlo fuera del hilo de la ventana).
    /// </summary>
    public ResultadoMacro Correr(string referencia, LibroCalculo calculo, LibroConFormato formato, string ruta, IAnfitrionVba anfitrion,
        string? hojaActiva, (int Fila, int Columna)? celdaActiva = null, CancellationToken detener = default, params object?[] argumentos)
    {
        var reloj = Stopwatch.StartNew();
        ResultadoMacro? res = null;
        var progreso = new ProgresoDeMacro(referencia);
        Progreso = progreso;

        EnSuHilo(() =>
        {
            var excel = new ExcelVba(calculo, formato, Fuentes, ruta, anfitrion, hojaActiva);

            if (celdaActiva is { } ca && hojaActiva is not null)
            {
                excel.Activar(hojaActiva, ca.Fila, ca.Columna);
            }

            // El interprete se queda (las variables de los modulos), pero con el Excel de ahora.
            _interprete ??= new Interprete(_modulos, anfitrion) { RespuestasSolas = RespuestasDeCadLink.QueTocanA(Fuentes) };
            var it = _interprete;
            it.Anfitrion = anfitrion;
            it.Excel = excel;
            it.ObjetoDelModulo = excel.ObjetoDelModulo;
            it.Detener = detener;
            excel.Interprete = it;
            var pasos0 = it.Pasos;
            progreso.Empezar(it);

            it.MacroDelBoton = referencia;

            try
            {
                it.Correr(referencia, argumentos);
                res = new ResultadoMacro(EstadoMacro.Terminada, null, null, reloj.Elapsed, it.Pasos - pasos0);
            }
            catch (NoSoportadoEnCadLink e)
            {
                res = new ResultadoMacro(EstadoMacro.NoSoportada, e.Message, it.Donde, reloj.Elapsed, it.Pasos - pasos0);
            }
            catch (MacroDetenida e)
            {
                // El porque, si CadLink dejo de esperar a ETABS (EsperaDeOtroPrograma).
                res = new ResultadoMacro(EstadoMacro.Detenida, e.Message, it.Donde, reloj.Elapsed, it.Pasos - pasos0);
            }
            catch (ErrorQueSeRepite e)
            {
                res = new ResultadoMacro(EstadoMacro.ConError, e.Message, it.Donde, reloj.Elapsed, it.Pasos - pasos0);
            }
            catch (Exception e) when (Interprete.Atendible(e))
            {
                var ev = Interprete.AErrorVba(e, it);
                res = new ResultadoMacro(EstadoMacro.ConError, $"Se ha producido el error '{ev.Numero}' en tiempo de ejecución:\n\n{ev.Message}", it.Donde, reloj.Elapsed, it.Pasos - pasos0);
            }
            finally
            {
                calculo.Manual = false;
                PonerAlDiaLaBase(calculo, anfitrion);
                TerminarCuadros(it, res?.Estado != EstadoMacro.Detenida, anfitrion);
                AlTerminar(anfitrion);
                progreso.Terminar();
            }
        });
        return res ?? new ResultadoMacro(EstadoMacro.ConError, "La macro no terminó.", null, reloj.Elapsed, 0);
    }

    /// <summary>
    /// El libro de cargas: las macros que limpian un bloque de ANALISIS (ResetBloque) le vuelven a escribir las
    /// formulas de antes, que no buscan en la BASE DE MATERIALES; CadLink las pone al dia
    /// (Proyecto/BaseDeMateriales.cs). Un fallo ahi no tapa lo que paso en la macro.
    /// </summary>
    private static void PonerAlDiaLaBase(LibroCalculo calculo, IAnfitrionVba anfitrion)
    {
        try
        {
            Proyecto.BaseDeMateriales.AlTerminarMacro(calculo);
        }
        catch (Exception e) when (Interprete.Atendible(e))
        {
            anfitrion.Anotar("Al poner al día las fórmulas de la base de materiales: " + e.Message);
        }
    }

    /// <summary>
    /// Los cuadros que un boton de CadLink junto y no alcanzo a poner en su cuadro final salen ahora
    /// (Interprete.TerminarCuadros), sin que un fallo ahi tape lo que paso en la macro.
    /// </summary>
    private static void TerminarCuadros(Interprete it, bool mostrar, IAnfitrionVba anfitrion)
    {
        try
        {
            it.TerminarCuadros(mostrar);
        }
        catch (Exception e) when (Interprete.Atendible(e))
        {
            anfitrion.Anotar("Al mostrar los cuadros pendientes: " + e.Message);
        }
    }

    /// <summary>Un evento de una hoja (Worksheet_Change) despues de que el usuario escribio en la app.</summary>
    public ResultadoMacro? Evento(string codigoDeHoja, string evento, LibroCalculo calculo, LibroConFormato formato, string ruta, IAnfitrionVba anfitrion,
        string hoja, RangoCeldas destino)
    {
        if (!TieneEvento(codigoDeHoja, evento))
        {
            return null;
        }

        var referencia = codigoDeHoja + "." + evento;
        var reloj = Stopwatch.StartNew();
        ResultadoMacro? res = null;

        EnSuHilo(() =>
        {
            var excel = new ExcelVba(calculo, formato, Fuentes, ruta, anfitrion, hoja);
            _interprete ??= new Interprete(_modulos, anfitrion) { RespuestasSolas = RespuestasDeCadLink.QueTocanA(Fuentes) };
            var it = _interprete;
            it.Anfitrion = anfitrion;
            it.Excel = excel;
            it.ObjetoDelModulo = excel.ObjetoDelModulo;

            // El evento no se detiene con el «Detener macro» de un boton anterior (el interprete es el mismo).
            it.Detener = CancellationToken.None;
            excel.Interprete = it;

            try
            {
                var objetivo = new RangoVba(excel.Hoja(hoja)!, destino);
                it.Correr(referencia, objetivo);
                res = new ResultadoMacro(EstadoMacro.Terminada, null, null, reloj.Elapsed, 0);
            }
            catch (NoSoportadoEnCadLink e)
            {
                res = new ResultadoMacro(EstadoMacro.NoSoportada, e.Message, it.Donde, reloj.Elapsed, 0);
            }
            catch (ErrorQueSeRepite e)
            {
                res = new ResultadoMacro(EstadoMacro.ConError, e.Message, it.Donde, reloj.Elapsed, 0);
            }
            catch (Exception e) when (Interprete.Atendible(e))
            {
                var ev = Interprete.AErrorVba(e, it);
                res = new ResultadoMacro(EstadoMacro.ConError, $"Error {ev.Numero}: {ev.Message}", it.Donde, reloj.Elapsed, 0);
            }
            finally
            {
                calculo.Manual = false;
                AlTerminar(anfitrion);
            }
        });
        return res;
    }

    /// <summary>
    /// Lo que el anfitrion deja como estaba al terminar la macro (las unidades de ETABS y SAP2000),
    /// en el hilo de la macro, sin que un fallo ahi tape lo que paso en la macro.
    /// </summary>
    private static void AlTerminar(IAnfitrionVba anfitrion)
    {
        try
        {
            anfitrion.AlTerminar();
        }
        catch (Exception e) when (Interprete.Atendible(e))
        {
            anfitrion.Anotar("Al terminar la macro: " + e.Message);
        }
    }

    /// <summary>Un anfitrion que no muestra nada (para Revisar, que no corre nada).</summary>
    private sealed class AnfitrionMudo : IAnfitrionVba
    {
        public int Mensaje(string texto, int botones, string titulo) => 1;

        public string? Pedir(string texto, string titulo, string porOmision) => null;

        public void Estado(string? texto)
        {
        }

        public void Anotar(string linea)
        {
        }

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => null;

        public ObjetoExterno? Obtener(string? ruta, string? clase) => null;

        public Type? Tipo(string nombre) => null;

        public IEnumerable<Type> QuienDeclara(string miembro) => Array.Empty<Type>();
    }
}
