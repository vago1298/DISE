using System.Text;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  CORRER UNA MACRO DENTRO DE CADLINK
//
//  El Interprete recorre el arbol de los modulos (Analizador) y hace lo que haria VBA:
//    - las variables de cada procedimiento se crean al entrar, con su tipo (como VBA: un Dim
//      dentro de un For no reinicia la variable); las del modulo duran mientras CadLink tenga
//      abierto el libro, igual que en Excel (el boton «Conectar ETABS» deja la conexion en una
//      variable del modulo y «Extraer modos» la usa);
//    - los argumentos van ByRef salvo ByVal o un parentesis («Foo (x)»), y una funcion devuelve
//      lo que se asigno a su nombre;
//    - On Error GoTo / Resume Next / Resume Etiqueta / Err, como VBA: un error en un
//      procedimiento sin manejador sube al que lo llamo;
//    - GoTo salta a una etiqueta del mismo bloque o de uno que lo contiene (el «continue» de
//      las macros: «GoTo Siguiente» junto al Next).
//  Lo de Excel (Range, Cells, Worksheets...) lo da el objeto global (ExcelVba) y lo de ETABS el
//  anfitrion (IAnfitrionVba), que tambien muestra los MsgBox e InputBox.
// ============================================================================

/// <summary>Lo que la macro necesita de CadLink: los cuadros, la barra de estado y la API de ETABS/SAP2000.</summary>
public interface IAnfitrionVba
{
    /// <summary>MsgBox: devuelve el boton (vbOK=1, vbCancel=2, vbYes=6, vbNo=7...).</summary>
    int Mensaje(string texto, int botones, string titulo);

    /// <summary>InputBox: lo que escribio el usuario, o null si cancelo.</summary>
    string? Pedir(string texto, string titulo, string porOmision);

    /// <summary>Application.StatusBar (null = la de siempre).</summary>
    void Estado(string? texto);

    /// <summary>Debug.Print y avisos de la macro.</summary>
    void Anotar(string linea);

    /// <summary>DoEvents.</summary>
    void Esperar();

    /// <summary>New ETABSv1.Helper / CreateObject(...): un objeto de otro programa, o null si no se conoce.</summary>
    ObjetoExterno? Crear(string clase);

    /// <summary>GetObject(ruta, clase).</summary>
    ObjetoExterno? Obtener(string? ruta, string? clase);

    /// <summary>Un tipo de la libreria de otro programa («ETABSv1.cSapModel», «ETABSv1.eUnits»), o null.</summary>
    Type? Tipo(string nombre);

    /// <summary>Las interfaces de esa libreria que declaran un miembro.</summary>
    IEnumerable<Type> QuienDeclara(string miembro);

    /// <summary>
    /// Al terminar cada macro, en su hilo (donde siguen vivos los objetos de ETABS que uso): lo que
    /// CadLink tenga que dejar como estaba. La App le regresa a ETABS y a SAP2000 las unidades que
    /// tenian cuando la macro se conecto (CadLink.Etabs/ObjetosCsi.AlTerminarLaMacro), aunque la macro
    /// no lo haga. Por omision no hace nada: un anfitrion sin ETABS no tiene que escribirlo.
    /// </summary>
    void AlTerminar()
    {
    }

    /// <summary>
    /// CadLink dejo de esperar a ese programa en esta macro («ETABS», «SAP2000» o «ETABS o SAP2000»: lo que dice
    /// EsperaDeOtroPrograma), porque se pulso «Detener macro» o porque no se quiso seguir esperando. Llega en el
    /// hilo de la macro, antes de AlTerminar: la App ya no le pide nada mas a ese programa al terminar (regresarle
    /// sus unidades), porque tampoco contestaria y la macro tardaria en detenerse. Por omision no hace nada.
    /// </summary>
    void NoContesto(string programa)
    {
    }

    /// <summary>
    /// La carpeta donde van las copias de este libro que hacen los botones de CadLink (Macros/CopiasVba: «DISEÑAR TODAS LAS
    /// TRABES» deja cada trabe en su libro, «AGREGAR TRABE» hace uno nuevo): la de las hojas de la memoria abierta o, sin
    /// memoria, la de las copias sueltas, donde van hoy las de «Copia nueva». Null si este anfitrión no hace copias (por omisión).
    /// </summary>
    string? CarpetaDeCopias() => null;

    /// <summary>
    /// La hoja de la empresa de la que salió este libro (la de Plantillas/Hojas): su nombre da el de las copias («… - T25X50.xlsm»)
    /// y es la que copia «AGREGAR TRABE». Null si no se sabe (por omisión): entonces las copias se llaman como el libro.
    /// </summary>
    string? PlantillaDelLibro() => null;

    /// <summary>
    /// Una copia ya escrita en CarpetaDeCopias, en el hilo de la macro: la App la agrega a la memoria abierta con su sección (si
    /// «nueva»; una que se reemplazó ya la tiene) y olvida lo que tuviera calculado de ese archivo. «nombre» es el del elemento
    /// («T25X50»). Por omisión no hace nada.
    /// </summary>
    void CopiaLista(string ruta, string nombre, bool nueva)
    {
    }
}

public sealed partial class Interprete
{
    private readonly Dictionary<string, EstadoModulo> _modulos = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<EstadoModulo> _orden = new();
    private readonly Dictionary<string, Variable> _variablesPublicas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ConstanteVba> _constantesPublicas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Procedimiento> _procedimientosPublicos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Procedimiento, InfoProc> _info = new();
    private readonly Dictionary<TipoDefinido, Dictionary<string, int>> _indicesDeTipo = new();
    private int _profundidad;
    private long _pasos;
    private (Instr? Instruccion, Procedimiento? Proc) _actual;

    public Interprete(IEnumerable<ModuloVba> modulos, IAnfitrionVba anfitrion)
    {
        _anfitrion = anfitrion;
        Puente.QuienDeclara = anfitrion.QuienDeclara;
        Puente.Anfitrion = anfitrion;

        foreach (var m in modulos)
        {
            var e = new EstadoModulo(m);
            _modulos[m.Nombre] = e;
            _orden.Add(e);
        }

        foreach (var e in _orden)
        {
            foreach (var (nombre, tipo, valor, publica) in e.M.Constantes)
            {
                var c = new ConstanteVba(valor, tipo, e);
                e.Constantes[nombre] = c;

                if (publica && !e.M.EsDocumento)
                {
                    _constantesPublicas.TryAdd(nombre, c);
                }
            }

            foreach (var p in e.M.Procedimientos.Values)
            {
                if (p.Publico && !e.M.EsDocumento)
                {
                    _procedimientosPublicos.TryAdd(p.Nombre, p);
                }
            }
        }

        IniciarVariablesDeModulo();
    }

    /// <summary>Quien muestra los cuadros y da la API de ETABS. Se cambia en cada boton sin perder las variables de los modulos.</summary>
    public IAnfitrionVba Anfitrion
    {
        get => _anfitrion;
        set
        {
            _anfitrion = value;
            Puente.QuienDeclara = value.QuienDeclara;
            Puente.Anfitrion = value;
        }
    }

    private IAnfitrionVba _anfitrion;

    /// <summary>El objeto global de Excel: Application, ThisWorkbook, Range, Cells, Worksheets...</summary>
    public IObjetoVba? Excel { get; set; }

    /// <summary>El objeto de un modulo de documento («Hoja1» → su hoja; «ThisWorkbook» → el libro).</summary>
    public Func<string, IObjetoVba?>? ObjetoDelModulo { get; set; }

    public ErrVba Err { get; } = new();

    public PuenteNet Puente { get; } = new();

    /// <summary>«Detener macro»: se revisa entre instrucciones y mientras se espera a ETABS (PuenteNet).</summary>
    public CancellationToken Detener
    {
        get => Puente.Detener;
        set => Puente.Detener = value;
    }

    public IEnumerable<ModuloVba> Modulos => _orden.Select(e => e.M);

    /// <summary>Donde iba la macro (para el mensaje de un error): «Modulo.Proc, renglón N».</summary>
    public string Donde => _actual.Proc is { } p ? $"{p.Modulo.Nombre}.{p.Nombre}, renglón {_actual.Instruccion?.Renglon}" : string.Empty;

    /// <summary>Cuantas instrucciones lleva (para saber que sigue viva).</summary>
    public long Pasos => _pasos;

    /// <summary>El procedimiento que corre ahora (lo lee la barra de estado de la App desde su hilo: ProgresoDeMacro).</summary>
    internal string? ProcedimientoActual => _actual.Proc?.Nombre;

    private void IniciarVariablesDeModulo()
    {
        _variablesPublicas.Clear();

        foreach (var e in _orden)
        {
            e.Variables.Clear();
            var marco = new Marco(null, e.M, Array.Empty<Variable>());

            foreach (var d in e.M.Variables)
            {
                var v = CrearVariable(d, marco);
                e.Variables[d.Nombre] = v;

                if (d.Publica && !e.M.EsDocumento)
                {
                    _variablesPublicas.TryAdd(d.Nombre, v);
                }
            }
        }
    }

    // ------------------------------------------------------------------ buscar y correr

    /// <summary>
    /// El procedimiento de un boton o de Application.Run: «Macro1», «Módulo7.Macro1»,
    /// «'Libro.xlsm'!Macro1», «[0]!Macro1».
    /// </summary>
    public Procedimiento? Buscar(string referencia)
    {
        var r = referencia.Trim();
        var bang = r.LastIndexOf('!');

        if (bang >= 0)
        {
            r = r[(bang + 1)..];
        }

        r = r.Trim('\'', ' ');
        var punto = r.LastIndexOf('.');

        if (punto > 0 && _modulos.TryGetValue(r[..punto], out var mod))
        {
            return mod.M.Procedimientos.TryGetValue(r[(punto + 1)..], out var p) ? p : null;
        }

        if (_procedimientosPublicos.TryGetValue(r, out var pub))
        {
            return pub;
        }

        // Una macro privada o de una hoja tambien se puede asignar a un boton.
        foreach (var e in _orden)
        {
            if (e.M.Procedimientos.TryGetValue(r, out var p))
            {
                return p;
            }
        }

        return null;
    }

    /// <summary>Corre una macro desde el principio. Los errores que la macro no atendio salen como ErrorVba.</summary>
    public object? Correr(string referencia, params object?[] argumentos)
    {
        var p = Buscar(referencia) ?? throw new ErrorVba(35, $"No se encontró la macro «{referencia}».");
        return Correr(p, argumentos);
    }

    public object? Correr(Procedimiento p, params object?[] argumentos)
    {
        try
        {
            return LlamarConValores(p, ArgsVba.De(argumentos));
        }
        catch (FinDeMacro)
        {
            IniciarVariablesDeModulo();
            return null;
        }
        finally
        {
            CerrarArchivos();
        }
    }

    /// <summary>Un evento de una hoja o del libro (Worksheet_Change), si el modulo lo tiene. False si no hay.</summary>
    public bool Evento(string modulo, string evento, params object?[] argumentos)
    {
        if (!_modulos.TryGetValue(modulo, out var e) || !e.M.Procedimientos.TryGetValue(evento, out var p))
        {
            return false;
        }

        Correr(p, argumentos);
        return true;
    }

    public object? LlamarConValores(Procedimiento p, ArgsVba args)
    {
        var info = Info(p);
        var m = new Marco(p, p.Modulo, new Variable[p.CuantosLugares]);

        if (p.Modulo.EsDocumento)
        {
            m.Yo = ObjetoDelModulo?.Invoke(p.Modulo.Nombre);
        }

        // Los parametros.
        var usados = new bool[args.Count];

        for (var i = 0; i < p.Parametros.Count; i++)
        {
            var par = p.Parametros[i];
            object? valor = Ausente.Valor;
            Variable? refe = null;

            if (par.ParamArray)
            {
                var resto = new List<object?>();

                for (var k = i; k < args.Count; k++)
                {
                    resto.Add(args[k]);
                    usados[k] = true;
                }

                m.Lugares[i] = new Variable(ArregloVba.DeLista(resto)) { EsArreglo = true };
                continue;
            }

            for (var k = 0; k < args.Count; k++)
            {
                if (args.NombreDe(k) is { } n && string.Equals(n, par.Nombre, StringComparison.OrdinalIgnoreCase))
                {
                    valor = args[k];
                    refe = args.Refs?[k];
                    usados[k] = true;
                }
            }

            if (valor is Ausente && i < args.Posicionales)
            {
                valor = args[i];
                refe = args.Refs?[i];
                usados[i] = true;
            }

            var tipo = TipoDe(par.Tipo, p.Modulo);

            if (valor is Ausente)
            {
                if (!par.Opcional)
                {
                    throw new ErrorVba(449, $"Falta el argumento «{par.Nombre}» de {p.Nombre}.");
                }

                valor = par.PorOmision is not null
                    ? Evaluar(par.PorOmision, m)
                    : tipo == TipoVba.Variant ? Ausente.Valor : Vba.Inicial(tipo);
                m.Lugares[i] = NuevaConValor(valor, tipo, par.Tipo, par.EsArreglo);
                continue;
            }

            if (!par.PorValor && refe is not null)
            {
                m.Lugares[i] = refe;
                continue;
            }

            m.Lugares[i] = NuevaConValor(valor, tipo, par.Tipo, par.EsArreglo);
        }

        for (var k = 0; k < args.Count; k++)
        {
            if (!usados[k] && args[k] is not Ausente)
            {
                throw new ErrorVba(450, $"Sobran argumentos al llamar a {p.Nombre}.");
            }
        }

        // Las variables locales, con su tipo.
        for (var i = p.Parametros.Count; i < p.CuantosLugares; i++)
        {
            var d = info.Declaraciones[i];

            if (d is not null)
            {
                m.Lugares[i] = CrearVariable(d, m);
            }
            else if (info.Constantes[i] is { } c)
            {
                m.Lugares[i] = new Variable(Vba.Convertir(Evaluar(c.Valor, m), TipoDe(c.Tipo, p.Modulo)));
            }
            else
            {
                m.Lugares[i] = new Variable();
            }
        }

        if (p.EsFuncion)
        {
            var t = TipoDe(p.TipoRetorno, p.Modulo);
            m.Retorno = new Variable
            {
                Tipo = p.RetornaArreglo ? TipoVba.Variant : t,
                Clase = p.TipoRetorno,
                EsArreglo = p.RetornaArreglo,
                Valor = p.RetornaArreglo ? ArregloVacio(t, p.TipoRetorno) : t == TipoVba.Registro ? NuevoRegistro(p.TipoRetorno!, p.Modulo) : Vba.Inicial(t),
            };
        }

        if (++_profundidad > 1500)
        {
            _profundidad = 0;
            throw new ErrorVba(28);
        }

        // Mientras corre un procedimiento de un modulo de CadLink, lo que llame (las macros del libro)
        // corre «llamado por CadLink» (Juntar).
        var deCadLink = p.Modulo.DeCadLink;

        if (deCadLink)
        {
            _enCadLink++;
        }

        try
        {
            var f = Ejecutar(p.Cuerpo, m);

            if (f == Flujo.Salto)
            {
                throw new ErrorVba(5, $"No se encontró la etiqueta «{m.Salto}» en {p.Nombre}.");
            }
        }
        finally
        {
            _profundidad--;

            if (deCadLink)
            {
                _enCadLink--;
            }

            if (m.EnManejador)
            {
                Err.Limpiar();
            }
        }

        return m.Retorno?.Valor;
    }

    private Variable NuevaConValor(object? valor, TipoVba tipo, string? clase, bool esArreglo)
    {
        if (esArreglo)
        {
            return new Variable(Vba.CopiaDeValor(Vba.Simple(valor))) { Tipo = TipoVba.Variant, EsArreglo = true, Clase = clase };
        }

        if (tipo == TipoVba.Object)
        {
            return new Variable(valor ?? Nada.Valor) { Tipo = tipo, Clase = clase };
        }

        if (tipo == TipoVba.Registro)
        {
            return new Variable(Vba.CopiaDeValor(valor)) { Tipo = tipo, Clase = clase };
        }

        // Variant: un objeto se queda objeto (ByVal x de un Range); lo demas se copia.
        if (tipo == TipoVba.Variant)
        {
            return new Variable(valor is IObjetoVba or ObjetoExterno ? valor : Vba.CopiaDeValor(valor)) { Clase = clase };
        }

        return new Variable(Vba.Convertir(valor, tipo)) { Tipo = tipo, Clase = clase };
    }

    // ------------------------------------------------------------------ tipos y variables

    private static readonly HashSet<string> ClasesConocidas = new(StringComparer.OrdinalIgnoreCase)
    {
        "Object", "Range", "Worksheet", "Workbook", "Sheets", "Worksheets", "Collection", "Dictionary", "Scripting.Dictionary",
        "Application", "Excel.Range", "Excel.Worksheet", "Excel.Workbook", "Excel.Application", "Font", "Interior", "Borders",
        "Border", "Name", "Names", "Chart", "ChartObject", "Shape", "Series", "Axis", "Window", "Validation", "FormatCondition",
        "RegExp", "VBScript.RegExp", "MatchCollection", "Match", "Variant",
    };

    /// <summary>El tipo de VBA de un nombre de tipo (los de la API de ETABS que son enumeraciones valen como Long).</summary>
    internal TipoVba TipoDe(string? nombre, ModuloVba modulo)
    {
        var t = Vba.TipoDeNombre(nombre, n => BuscarTipo(n, modulo) is not null);

        if (t == TipoVba.Object && nombre is not null && !ClasesConocidas.Contains(nombre) && Anfitrion.Tipo(nombre) is { IsEnum: true })
        {
            return TipoVba.Long;
        }

        return t;
    }

    private TipoDefinido? BuscarTipo(string nombre, ModuloVba modulo)
    {
        if (modulo.Tipos.TryGetValue(nombre, out var t))
        {
            return t;
        }

        foreach (var e in _orden)
        {
            if (e.M.Tipos.TryGetValue(nombre, out t))
            {
                return t;
            }
        }

        return null;
    }

    private Variable CrearVariable(Declaracion d, Marco m)
    {
        var tipo = TipoDe(d.Tipo, m.Modulo);
        var v = new Variable { Tipo = tipo, Clase = d.Tipo, EsArreglo = d.EsArreglo, ConNew = d.ConNew };

        if (d.EsArreglo)
        {
            if (d.Dimensiones.Count > 0)
            {
                v.Valor = NuevoArreglo(Limites(d.Dimensiones, m), tipo, d.Tipo, m.Modulo);
                v.Fijo = true;
            }
            else
            {
                v.Valor = ArregloVacio(tipo, d.Tipo);
            }

            return v;
        }

        v.Valor = tipo == TipoVba.Registro ? NuevoRegistro(d.Tipo!, m.Modulo) : Vba.Inicial(tipo);
        return v;
    }

    private List<(int Desde, int Hasta)> Limites(List<Dimension> dims, Marco m)
    {
        var res = new List<(int, int)>();
        var base1 = m.Modulo.BaseUno ? 1 : 0;

        foreach (var d in dims)
        {
            var desde = d.Desde is null ? base1 : Vba.ALong(Evaluar(d.Desde, m));
            var hasta = Vba.ALong(Evaluar(d.Hasta, m));
            res.Add((desde, hasta));
        }

        return res;
    }

    private ArregloVba NuevoArreglo(List<(int Desde, int Hasta)> limites, TipoVba tipo, string? clase, ModuloVba modulo)
    {
        var inf = limites.Select(l => l.Desde).ToArray();
        var largo = limites.Select(l => Math.Max(l.Hasta - l.Desde + 1, 0)).ToArray();

        if (limites.Any(l => l.Hasta < l.Desde - 1))
        {
            throw new ErrorVba(9);
        }

        Func<object?>? inicial = tipo switch
        {
            TipoVba.Variant => null,
            TipoVba.Registro => () => NuevoRegistro(clase!, modulo),
            _ => () => Vba.Inicial(tipo),
        };

        return new ArregloVba(inf, largo, tipo, clase, inicial);
    }

    private static ArregloVba ArregloVacio(TipoVba tipo, string? clase) => new(Array.Empty<int>(), Array.Empty<int>(), tipo, clase, null);

    private RegistroVba NuevoRegistro(string nombreTipo, ModuloVba modulo)
    {
        var t = BuscarTipo(nombreTipo, modulo) ?? throw new ErrorVba(13, $"No se conoce el tipo «{nombreTipo}».");

        if (!_indicesDeTipo.TryGetValue(t, out var indices))
        {
            indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < t.CamposDelTipo.Count; i++)
            {
                indices[t.CamposDelTipo[i].Nombre] = i;
            }

            _indicesDeTipo[t] = indices;
        }

        var campos = new object?[t.CamposDelTipo.Count];
        var tipos = new TipoVba[t.CamposDelTipo.Count];
        var clases = new string?[t.CamposDelTipo.Count];
        var m = new Marco(null, modulo, Array.Empty<Variable>());

        for (var i = 0; i < t.CamposDelTipo.Count; i++)
        {
            var v = CrearVariable(t.CamposDelTipo[i], m);
            campos[i] = v.Valor;
            tipos[i] = v.EsArreglo ? TipoVba.Variant : v.Tipo;
            clases[i] = t.CamposDelTipo[i].Tipo;
        }

        return new RegistroVba(t, indices, campos, tipos, clases);
    }

    /// <summary>Lee una variable (una «As New» se crea al usarla).</summary>
    private object? Leer(Variable v)
    {
        if (v.ConNew && v.Valor is Nada && v.Clase is not null)
        {
            v.Valor = Nuevo(v.Clase);
        }

        return v.Valor;
    }

    /// <summary>Asigna a una variable con las reglas de su tipo.</summary>
    internal void Poner(Variable v, object? valor, bool conSet)
    {
        if (v.EsArreglo && v.Tipo != TipoVba.Variant)
        {
            valor = Vba.Simple(valor);

            if (valor is not ArregloVba a)
            {
                throw new ErrorVba(13);
            }

            if (v.Fijo)
            {
                throw new ErrorVba(10);
            }

            v.Valor = a.Copia();
            return;
        }

        switch (v.Tipo)
        {
            case TipoVba.Object:
                if (!conSet && valor is not (IObjetoVba or ObjetoExterno or Nada or null))
                {
                    throw new ErrorVba(91);
                }

                if (valor is ObjetoExterno x && v.Clase is not null && !ClasesConocidas.Contains(v.Clase) && Anfitrion.Tipo(v.Clase) is { } t && t.IsInstanceOfType(x.Real))
                {
                    // «Set mySapModel = ...» con «As ETABSv1.cSapModel»: se le habla por esa interfaz.
                    valor = new ObjetoExterno(x.Real, t);
                }

                v.Valor = valor ?? Nada.Valor;
                return;
            case TipoVba.Variant:
                v.Valor = conSet ? valor : Vba.CopiaDeValor(valor);
                return;
            case TipoVba.Registro:
                if (valor is not RegistroVba)
                {
                    throw new ErrorVba(13);
                }

                v.Valor = Vba.CopiaDeValor(valor);
                return;
            default:
                v.Valor = Vba.Convertir(valor, v.Tipo);
                return;
        }
    }

    // ------------------------------------------------------------------ preparar un procedimiento

    private sealed class InfoProc
    {
        public Declaracion?[] Declaraciones = Array.Empty<Declaracion?>();
        public (string Nombre, string? Tipo, Expr Valor)?[] Constantes = Array.Empty<(string, string?, Expr)?>();
    }

    private InfoProc Info(Procedimiento p)
    {
        if (_info.TryGetValue(p, out var info))
        {
            return info;
        }

        var lugares = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var decl = new List<Declaracion?>();
        var consts = new List<(string, string?, Expr)?>();

        foreach (var par in p.Parametros)
        {
            lugares[par.Nombre] = lugares.Count;
            decl.Add(null);
            consts.Add(null);
        }

        void Recorrer(List<Instr> bloque)
        {
            foreach (var ins in bloque)
            {
                switch (ins)
                {
                    case SDeclarar d:
                        foreach (var v in d.Variables)
                        {
                            if (lugares.TryAdd(v.Nombre, lugares.Count))
                            {
                                decl.Add(v);
                                consts.Add(null);
                            }
                        }

                        break;
                    case SConstante c:
                        foreach (var k in c.Constantes)
                        {
                            if (lugares.TryAdd(k.Nombre, lugares.Count))
                            {
                                decl.Add(null);
                                consts.Add(k);
                            }
                        }

                        break;
                    case SRedim r:
                        foreach (var (destino, _, _) in r.Arreglos)
                        {
                            if (destino is ENombre n && !lugares.ContainsKey(n.Nombre) && !EsDeModulo(n.Nombre, p.Modulo))
                            {
                                lugares[n.Nombre] = lugares.Count;
                                decl.Add(new Declaracion { Nombre = n.Nombre, EsArreglo = true });
                                consts.Add(null);
                            }
                        }

                        break;
                    case SSi s:
                        foreach (var (_, cuerpo) in s.Ramas)
                        {
                            Recorrer(cuerpo);
                        }

                        if (s.Sino is not null)
                        {
                            Recorrer(s.Sino);
                        }

                        break;
                    case SSeleccionar s:
                        foreach (var (_, cuerpo) in s.Casos)
                        {
                            Recorrer(cuerpo);
                        }

                        if (s.Sino is not null)
                        {
                            Recorrer(s.Sino);
                        }

                        break;
                    case SPara s:
                        Recorrer(s.Cuerpo);
                        break;
                    case SParaCada s:
                        Recorrer(s.Cuerpo);
                        break;
                    case SHacer s:
                        Recorrer(s.Cuerpo);
                        break;
                    case SCon s:
                        Recorrer(s.Cuerpo);
                        break;
                }
            }
        }

        Recorrer(p.Cuerpo);
        p.Lugares = lugares;
        p.CuantosLugares = lugares.Count;
        info = new InfoProc { Declaraciones = decl.ToArray(), Constantes = consts.ToArray() };
        _info[p] = info;
        return info;
    }

    private bool EsDeModulo(string nombre, ModuloVba modulo) =>
        (_modulos.TryGetValue(modulo.Nombre, out var e) && e.Variables.ContainsKey(nombre)) || _variablesPublicas.ContainsKey(nombre);

    // ------------------------------------------------------------------ los nombres

    private abstract class Enlace
    {
    }

    private sealed class ELugar : Enlace
    {
        public ELugar(int i) => Indice = i;

        public int Indice { get; }
    }

    private sealed class ERetorno : Enlace
    {
    }

    private sealed class EVariable : Enlace
    {
        public EVariable(Variable v) => V = v;

        public Variable V { get; }
    }

    private sealed class EConstante : Enlace
    {
        public EConstante(ConstanteVba c) => C = c;

        public ConstanteVba C { get; }
    }

    private sealed class EProc : Enlace
    {
        public EProc(Procedimiento p) => P = p;

        public Procedimiento P { get; }
    }

    private sealed class EModulo : Enlace
    {
        public EModulo(EstadoModulo m) => M = m;

        public EstadoModulo M { get; }
    }

    private sealed class EYo : Enlace
    {
    }

    private sealed class EErr : Enlace
    {
    }

    private sealed class EMiembroYo : Enlace
    {
        public EMiembroYo(string n) => Nombre = n;

        public string Nombre { get; }
    }

    private sealed class EExcel : Enlace
    {
        public EExcel(string n) => Nombre = n;

        public string Nombre { get; }
    }

    private sealed class EFuncion : Enlace
    {
        public EFuncion(string n) => Nombre = n;

        public string Nombre { get; }
    }

    private sealed class EFijo : Enlace
    {
        public EFijo(object? v) => V = v;

        public object? V { get; }
    }

    private sealed class EImplicita : Enlace
    {
        public EImplicita(string n) => Nombre = n;

        public string Nombre { get; }
    }

    private Enlace Resolver(ENombre n, Marco m)
    {
        if (n.Enlace is Enlace e)
        {
            return e;
        }

        e = Resolver(n.Nombre, m);

        // Los nombres del modulo de una hoja dependen de la hoja: no se guardan si no hay procedimiento.
        n.Enlace = e;
        return e;
    }

    private Enlace Resolver(string nombre, Marco m)
    {
        ContadoresDeMacro.Contar("nombres resueltos (sin lo ya resuelto)");
        if (m.Proc is { } p)
        {
            if (p.Lugares!.TryGetValue(nombre, out var i))
            {
                return new ELugar(i);
            }

            if (p.EsFuncion && string.Equals(nombre, p.Nombre, StringComparison.OrdinalIgnoreCase))
            {
                return new ERetorno();
            }
        }

        if (string.Equals(nombre, "Me", StringComparison.OrdinalIgnoreCase))
        {
            return new EYo();
        }

        if (string.Equals(nombre, "Err", StringComparison.OrdinalIgnoreCase))
        {
            return new EErr();
        }

        if (_modulos.TryGetValue(m.Modulo.Nombre, out var propio))
        {
            if (propio.Variables.TryGetValue(nombre, out var v))
            {
                return new EVariable(v);
            }

            if (propio.Constantes.TryGetValue(nombre, out var c))
            {
                return new EConstante(c);
            }

            if (propio.M.Procedimientos.TryGetValue(nombre, out var pr))
            {
                return new EProc(pr);
            }
        }

        if (_variablesPublicas.TryGetValue(nombre, out var vp))
        {
            return new EVariable(vp);
        }

        if (_constantesPublicas.TryGetValue(nombre, out var cp))
        {
            return new EConstante(cp);
        }

        if (_procedimientosPublicos.TryGetValue(nombre, out var pp))
        {
            return new EProc(pp);
        }

        if (_modulos.TryGetValue(nombre, out var mod))
        {
            return new EModulo(mod);
        }

        if (m.Modulo.EsDocumento && ObjetoDelModulo?.Invoke(m.Modulo.Nombre) is { } yo && yo.Tiene(nombre))
        {
            return new EMiembroYo(nombre);
        }

        // «VBA.IsNumeric(x)», «VBA.Left$(...)», «VBA.vbCrLf»: la biblioteca de VBA con su nombre (como en Excel).
        if (string.Equals(nombre, "VBA", StringComparison.OrdinalIgnoreCase))
        {
            return new EFijo(new LibreriaVba(this, m.Modulo));
        }

        if (Biblioteca.Constante(nombre, out var k))
        {
            return new EFijo(k);
        }

        if (Biblioteca.EsFuncion(nombre))
        {
            return new EFuncion(nombre);
        }

        if (Excel?.Tiene(nombre) == true)
        {
            return new EExcel(nombre);
        }

        if (m.Modulo.Explicito)
        {
            throw new NoSoportadoEnCadLink($"«{nombre}» (en {m.Modulo.Nombre}): CadLink no lo conoce todavía");
        }

        return new EImplicita(nombre);
    }

    /// <summary>La variable de un nombre (para asignarle o pasarla ByRef); null si no es variable.</summary>
    private Variable? VariableDe(ENombre n, Marco m)
    {
        switch (Resolver(n, m))
        {
            case ELugar l:
                return m.Lugares[l.Indice];
            case ERetorno:
                return m.Retorno;
            case EVariable v:
                return v.V;
            case EImplicita im:
                m.Implicitas ??= new Dictionary<string, Variable>(StringComparer.OrdinalIgnoreCase);

                if (!m.Implicitas.TryGetValue(im.Nombre, out var x))
                {
                    m.Implicitas[im.Nombre] = x = new Variable();
                }

                return x;
            default:
                return null;
        }
    }

    private object? ValorDeConstante(ConstanteVba c)
    {
        if (c.Lista)
        {
            return c.Valor;
        }

        if (c.Calculando)
        {
            throw new ErrorVba(5, "Una constante depende de sí misma.");
        }

        c.Calculando = true;

        try
        {
            var m = new Marco(null, c.Modulo.M, Array.Empty<Variable>());
            var v = Evaluar(c.Expr, m);
            c.Valor = c.Tipo is null ? v : Vba.Convertir(v, TipoDe(c.Tipo, c.Modulo.M));
            c.Lista = true;
            return c.Valor;
        }
        finally
        {
            c.Calculando = false;
        }
    }

    // ------------------------------------------------------------------ estado

    private sealed class EstadoModulo
    {
        public EstadoModulo(ModuloVba m) => M = m;

        public ModuloVba M { get; }

        public Dictionary<string, Variable> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, ConstanteVba> Constantes { get; } = new(StringComparer.OrdinalIgnoreCase);

        private ModuloComoObjeto? _objeto;

        public ModuloComoObjeto Objeto(Interprete it) => _objeto ??= new ModuloComoObjeto(it, this);
    }

    private sealed class ConstanteVba
    {
        public ConstanteVba(Expr e, string? tipo, EstadoModulo m)
        {
            Expr = e;
            Tipo = tipo;
            Modulo = m;
        }

        public Expr Expr { get; }

        public string? Tipo { get; }

        public EstadoModulo Modulo { get; }

        public object? Valor;
        public bool Lista;
        public bool Calculando;
    }

    private sealed class Marco
    {
        public Marco(Procedimiento? proc, ModuloVba modulo, Variable[] lugares)
        {
            Proc = proc;
            Modulo = modulo;
            Lugares = lugares;
        }

        public Procedimiento? Proc { get; }

        public ModuloVba Modulo { get; }

        public Variable[] Lugares { get; }

        public Dictionary<string, Variable>? Implicitas;
        public Variable? Retorno;
        public IObjetoVba? Yo;
        public List<object?> Con { get; } = new();
        public ModoEnError Modo;
        public string? EtiquetaDeError;
        public bool EnManejador;
        public string? Salto;

        /// <summary>Cuantas veces cayo cada error en cada instruccion (para ErrorQueSeRepite).</summary>
        public Dictionary<(Instr, int), int>? Repetidos;
    }

    private enum Flujo
    {
        Normal,
        SalirFor,
        SalirDo,
        SalirProc,
        Salto,
    }

    /// <summary>Un modulo usado como objeto: «Módulo7.Macro1», «CadLinkEspectros.Cargar x», «Hoja1.Range("A1")».</summary>
    private sealed class ModuloComoObjeto : ObjetoVba
    {
        private readonly Interprete _it;
        private readonly EstadoModulo _m;

        public ModuloComoObjeto(Interprete it, EstadoModulo m)
        {
            _it = it;
            _m = m;
        }

        private IObjetoVba? ObjetoDelModulo => _m.M.EsDocumento ? _it.ObjetoDelModulo?.Invoke(_m.M.Nombre) : null;

        public override string Tipo => ObjetoDelModulo?.Tipo ?? _m.M.Nombre;

        public override bool TienePorOmision => ObjetoDelModulo?.TienePorOmision ?? false;

        public override bool Tiene(string miembro) =>
            _m.M.Procedimientos.ContainsKey(miembro) || _m.Variables.ContainsKey(miembro) || _m.Constantes.ContainsKey(miembro) || ObjetoDelModulo?.Tiene(miembro) == true;

        public override bool EsElMismo(IObjetoVba otro) =>
            ReferenceEquals(this, otro) || (ObjetoDelModulo is { } d && (otro is ModuloComoObjeto o ? o.ObjetoDelModulo is { } od && d.EsElMismo(od) : d.EsElMismo(otro)));

        public override object? Leer(string miembro, ArgsVba args)
        {
            if (_m.M.Procedimientos.TryGetValue(miembro, out var p))
            {
                return _it.LlamarConValores(p, args);
            }

            if (_m.Variables.TryGetValue(miembro, out var v))
            {
                return args.Count == 0 ? _it.Leer(v) : _it.Indexar(_it.Leer(v), args);
            }

            if (_m.Constantes.TryGetValue(miembro, out var c))
            {
                return _it.ValorDeConstante(c);
            }

            if (ObjetoDelModulo is { } d)
            {
                return d.Leer(miembro, args);
            }

            throw NoAdmite(miembro);
        }

        public override void Escribir(string miembro, ArgsVba args, object? valor)
        {
            if (_m.Variables.TryGetValue(miembro, out var v) && args.Count == 0)
            {
                _it.Poner(v, valor, Vba.EsObjeto(valor));
                return;
            }

            if (ObjetoDelModulo is { } d)
            {
                d.Escribir(miembro, args, valor);
                return;
            }

            throw NoAdmite(miembro);
        }
    }

    private IObjetoVba ObjetoDe(EstadoModulo m) => m.M.EsDocumento && ObjetoDelModulo?.Invoke(m.M.Nombre) is { } d ? d : m.Objeto(this);

    // ------------------------------------------------------------------ archivos de texto

    private readonly Dictionary<int, StreamWriter> _archivos = new();

    internal int ArchivoLibre()
    {
        for (var i = 1; i < 512; i++)
        {
            if (!_archivos.ContainsKey(i))
            {
                return i;
            }
        }

        throw new ErrorVba(67, "Demasiados archivos");
    }

    private void CerrarArchivos()
    {
        foreach (var w in _archivos.Values)
        {
            try
            {
                w.Dispose();
            }
            catch (IOException)
            {
                // ya cerrado
            }
        }

        _archivos.Clear();
    }

    // ------------------------------------------------------------------ cuadros repetidos

    private string? _ultimoMensaje;
    private int _vecesMensaje;
    private long _pasoMensaje;

    /// <summary>
    /// El mismo MsgBox cinco veces seguidas, con pocas instrucciones entre uno y otro: la macro
    /// quedo dando vueltas (un manejador de errores que regresa al error) y el usuario solo veria
    /// el cuadro una y otra vez. Se detiene.
    /// </summary>
    internal void MensajeRepetido(string texto)
    {
        if (texto == _ultimoMensaje && _pasos - _pasoMensaje < 2000)
        {
            if (++_vecesMensaje >= 5)
            {
                _vecesMensaje = 0;
                throw new ErrorQueSeRepite(new ErrorVba(5, "el mismo mensaje: «" + (texto.Length > 120 ? texto[..120] + "…" : texto) + "»"), Donde);
            }
        }
        else
        {
            _ultimoMensaje = texto;
            _vecesMensaje = 1;
        }

        _pasoMensaje = _pasos;
    }

    // ------------------------------------------------------------------ los cuadros de un boton de CadLink

    // UN BOTON DE CADLINK QUE CORRE VARIAS MACROS DEL LIBRO MUESTRA UN SOLO CUADRO. Cada macro del
    // libro termina con su MsgBox («Proceso completado», «Exportacion completada»...): pulsadas una por
    // una, el ingeniero ve uno por boton; corridas por un modulo de CadLink («LEER TODO DE ETABS» de
    // CadLinkMampo), veria cuatro o cinco seguidos y el del modulo al final. Por eso el modulo puede
    // pedir (CadLinkJuntarCuadros True) que esos cuadros no salgan: el interprete los guarda y el
    // modulo los recoge (CadLinkCuadros) y los pone en su cuadro final, con el paso al que son.
    //
    // Se juntan solo los MsgBox de un solo boton (Aceptar) de un modulo del libro mientras corre un
    // procedimiento de un modulo de CadLink, informen o avisen de un error: se juntan tambien los de
    // error porque el cuadro final los dice primero («Lo que no se pudo»), con el paso en que salieron
    // y lo que el modulo hizo despues; uno suelto («Error PierForce ret=1») no dice de que paso es, y el
    // usuario pidio un solo cuadro. Una pregunta (Si/No, Aceptar/Cancelar) y un InputBox salen siempre
    // en su momento: la macro necesita la respuesta. Cada cuadro juntado va tambien a la bitacora.
    // Lo que el modulo no alcanzo a recoger (se detuvo por un error suyo) sale al terminar la corrida,
    // uno por uno, como habria salido (TerminarCuadros): nada se pierde. Los modulos de CadLink que no
    // lo piden (CadLinkTrabes, CadLinkModos) siguen como antes: los cuadros de las macros que llaman
    // salen en su momento.

    /// <summary>Un MsgBox de una macro del libro que se junto para el cuadro final de un modulo de CadLink.</summary>
    public sealed record CuadroJuntado(int Botones, string Titulo, string Texto, string Macro);

    /// <summary>Cuantos procedimientos de modulos de CadLink estan corriendo (LlamarConValores).</summary>
    private int _enCadLink;

    /// <summary>Si un modulo de CadLink pidio juntar los cuadros (CadLinkJuntarCuadros).</summary>
    private bool _juntarCuadros;

    private readonly List<CuadroJuntado> _juntados = new();

    /// <summary>Los cuadros juntados que el modulo todavia no recoge (para la prueba).</summary>
    public IReadOnlyList<CuadroJuntado> Juntados => _juntados;

    /// <summary>CadLinkJuntarCuadros si: solo desde un modulo de CadLink.</summary>
    internal void JuntarCuadros(bool si, ModuloVba desde)
    {
        if (!desde.DeCadLink)
        {
            throw new ErrorVba(5, "CadLinkJuntarCuadros solo se puede usar en un módulo de CadLink.");
        }

        _juntarCuadros = si;
    }

    /// <summary>
    /// Un MsgBox: true si se junto (no se muestra; la macro recibe vbOK, lo que habria pulsado el
    /// usuario). Ver arriba que se junta y por que.
    /// </summary>
    internal bool Juntar(string texto, int botones, string titulo, ModuloVba modulo)
    {
        if (!_juntarCuadros || _enCadLink == 0 || modulo.DeCadLink || (botones & 7) != 0)
        {
            return false;
        }

        var macro = _actual.Proc is { } p && ReferenceEquals(p.Modulo, modulo) ? $"{modulo.Nombre}.{p.Nombre}" : modulo.Nombre;
        _juntados.Add(new CuadroJuntado(botones, titulo, texto, macro));
        Anotar($"Cuadro de {macro} (va al cuadro final de CadLink): {texto.Replace("\r\n", " / ").Replace("\n", " / ")}");
        return true;
    }

    /// <summary>
    /// CadLinkCuadros(): los cuadros juntados desde la ultima vez, en una tabla de VBA (1 a n, 1 a 3):
    /// los botones y el icono del MsgBox (vbCritical, vbExclamation...), la macro que lo mostro y su
    /// texto. Empty si no hay ninguno. Los recogidos ya no salen al final.
    /// </summary>
    internal object? RecogerCuadros(ModuloVba desde)
    {
        if (!desde.DeCadLink)
        {
            throw new ErrorVba(5, "CadLinkCuadros solo se puede usar en un módulo de CadLink.");
        }

        if (_juntados.Count == 0)
        {
            return null;    // Empty
        }

        var t = ArregloVba.Tabla(_juntados.Count, 3);

        for (var i = 0; i < _juntados.Count; i++)
        {
            t[i + 1, 1] = _juntados[i].Botones;
            t[i + 1, 2] = _juntados[i].Macro;
            t[i + 1, 3] = _juntados[i].Texto;
        }

        _juntados.Clear();
        return t;
    }

    /// <summary>
    /// Al terminar la corrida de un boton: ya no se juntan cuadros, y los que el modulo no recogio se
    /// muestran ahora, uno por uno, como habrian salido (salvo si el usuario detuvo la macro: ya estan
    /// en la bitacora).
    /// </summary>
    public void TerminarCuadros(bool mostrarLosPendientes)
    {
        var pendientes = _juntados.ToList();
        _juntados.Clear();
        _juntarCuadros = false;
        _enCadLink = 0;

        if (!mostrarLosPendientes)
        {
            return;
        }

        foreach (var c in pendientes)
        {
            Anfitrion.Mensaje(c.Texto, c.Botones, c.Titulo);
        }
    }

    // ------------------------------------------------------------------ Dir

    private List<string>? _dir;

    /// <summary>Dir(patron): el primer archivo que coincide; Dir() el siguiente; "" al terminar.</summary>
    internal string Dir(string? patron)
    {
        if (patron is not null)
        {
            _dir = new List<string>();

            try
            {
                var carpeta = Path.GetDirectoryName(patron);
                var nombre = Path.GetFileName(patron);

                if (string.IsNullOrEmpty(carpeta))
                {
                    carpeta = Environment.CurrentDirectory;
                }

                if (string.IsNullOrEmpty(nombre))
                {
                    nombre = "*";
                }

                if (Directory.Exists(carpeta))
                {
                    _dir.AddRange(Directory.GetFiles(carpeta, nombre).Select(Path.GetFileName).OfType<string>());
                }
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                _dir.Clear();
            }
        }

        if (_dir is null || _dir.Count == 0)
        {
            return string.Empty;
        }

        var r = _dir[0];
        _dir.RemoveAt(0);
        return r;
    }

    // ------------------------------------------------------------------ bitacora

    internal void Anotar(string linea) => Anfitrion.Anotar(linea);

    /// <summary>Los cuadros de este libro que CadLink contesta solo (RespuestasDeCadLink.QueTocanA; lo pone MacrosDelLibro).</summary>
    internal IReadOnlyList<RespuestaDeCadLink> RespuestasSolas { get; set; } = Array.Empty<RespuestaDeCadLink>();

    /// <summary>La macro que se pidio correr (la del boton, como la da MacrosDelLibro.Correr: «Modulo.Macro» o «Macro»).</summary>
    internal string? MacroDelBoton { get; set; }

    /// <summary>
    /// Si el MsgBox que va a mostrar la macro es uno de los que CadLink contesta solo: la respuesta (vbYes...), y queda
    /// en la bitacora; null si sale como siempre.
    /// </summary>
    internal int? RespuestaSola(string texto, int botones, ModuloVba modulo)
    {
        if (RespuestasSolas.Count == 0 || modulo.DeCadLink)
        {
            return null;
        }

        foreach (var r in RespuestasSolas)
        {
            if (r.EsEste(modulo.Nombre, MacroDelBoton, texto, botones))
            {
                Anotar($"Cuadro de {modulo.Nombre} ({MacroDelBoton}) contestado por CadLink ({(r.Respuesta == 6 ? "Sí" : r.Respuesta.ToString(System.Globalization.CultureInfo.InvariantCulture))}): {r.Porque}. " +
                       $"Decía: {texto.Replace("\r\n", " / ").Replace("\n", " / ")}");
                return r.Respuesta;
            }
        }

        return null;
    }

    internal static string Unir(IEnumerable<object?> partes)
    {
        var sb = new StringBuilder();

        foreach (var p in partes)
        {
            sb.Append(Vba.Simple(p) is Nulo ? "Null" : Vba.ACadena(p));
        }

        return sb.ToString();
    }
}

/// <summary>«VBA.»: las funciones y constantes de VBA pedidas con el nombre de su biblioteca (VBA.IsNumeric, VBA.Trim$).</summary>
internal sealed class LibreriaVba : ObjetoVba
{
    private readonly Interprete _it;
    private readonly ModuloVba _modulo;

    public LibreriaVba(Interprete it, ModuloVba modulo)
    {
        _it = it;
        _modulo = modulo;
    }

    public override string Tipo => "VBA";

    public override bool Tiene(string miembro) => Biblioteca.EsFuncion(miembro) || Biblioteca.Constante(miembro, out _);

    public override object? Leer(string miembro, ArgsVba args)
    {
        if (Biblioteca.EsFuncion(miembro))
        {
            return Biblioteca.Llamar(_it, miembro, args, _modulo);
        }

        if (Biblioteca.Constante(miembro, out var k))
        {
            return k;
        }

        throw new NoSoportadoEnCadLink("VBA." + miembro);
    }
}
