using System.Reflection;
using System.Text;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS INSTRUCCIONES Y LAS EXPRESIONES
//
//  Cada bloque (el cuerpo de un Sub, de un If, de un For) se corre instruccion por instruccion.
//  Un error dentro de una instruccion:
//    - con «On Error Resume Next», se anota en Err y se sigue con la instruccion siguiente del
//      mismo bloque (la que va despues de la que fallo, como VBA);
//    - con «On Error GoTo Etiqueta», se salta a la etiqueta (se busca en el bloque y en los que
//      lo contienen) y mientras se atiende, otro error sube al procedimiento que llamo;
//    - sin manejador, sube al que llamo; si nadie lo atiende, la macro se detiene y CadLink
//      muestra el error con el renglon, como el cuadro de «Depurar» de Excel.
// ============================================================================

public sealed partial class Interprete
{
    static Interprete()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    private Flujo Ejecutar(List<Instr> bloque, Marco m)
    {
        var i = 0;

        while (i < bloque.Count)
        {
            var ins = bloque[i];
            Flujo f;

            try
            {
                f = Instruccion(ins, m);
            }
            catch (Exception ex) when (m.Modo is ModoEnError.SiguienteInstruccion or ModoEnError.IrAEtiqueta && !m.EnManejador && Atendible(ex))
            {
                var e = AErrorVba(ex, this);
                Err.Poner(e);

                if (m.Modo == ModoEnError.SiguienteInstruccion)
                {
                    i++;
                    continue;
                }

                // El mismo error en la misma instruccion, una y otra vez: el manejador regresa ahi.
                m.Repetidos ??= new Dictionary<(Instr, int), int>();
                var clave = (_actual.Instruccion ?? ins, e.Numero);
                m.Repetidos[clave] = m.Repetidos.TryGetValue(clave, out var n) ? n + 1 : 1;

                if (m.Repetidos[clave] > ErrorQueSeRepite.Veces)
                {
                    throw new ErrorQueSeRepite(e, Donde);
                }

                m.EnManejador = true;
                m.Salto = m.EtiquetaDeError;
                f = Flujo.Salto;
            }

            if (f == Flujo.Normal)
            {
                i++;
                continue;
            }

            if (f == Flujo.Salto && Etiqueta(bloque, m.Salto!) is var k && k >= 0)
            {
                m.Salto = null;
                i = k + 1;
                continue;
            }

            return f;
        }

        return Flujo.Normal;
    }

    private static int Etiqueta(List<Instr> bloque, string nombre)
    {
        for (var i = 0; i < bloque.Count; i++)
        {
            if (bloque[i] is SEtiqueta e && string.Equals(e.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    internal static bool Atendible(Exception ex) =>
        ex is not (NoSoportadoEnCadLink or FinDeMacro or MacroDetenida or ErrorQueSeRepite or OutOfMemoryException or StackOverflowException);

    /// <summary>Cualquier falla como el error de VBA que daria Excel.</summary>
    internal static ErrorVba AErrorVba(Exception ex, Interprete? it = null)
    {
        while (ex is TargetInvocationException && ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        if (ex is ErrorVba e)
        {
            return e;
        }

        // Una falla de .NET (no de la macro) se anota: si fuera de CadLink, aqui se ve.
        it?.Anotar($"(aviso) {it.Donde}: {ex.GetType().Name}: {ex.Message}");

        return ex switch
        {
            InvalidCastException or FormatException => new ErrorVba(13),
            IndexOutOfRangeException or ArgumentOutOfRangeException => new ErrorVba(9),
            DivideByZeroException => new ErrorVba(11),
            OverflowException => new ErrorVba(6),
            KeyNotFoundException => new ErrorVba(5),
            NullReferenceException => new ErrorVba(91),
            FileNotFoundException => new ErrorVba(53),
            DirectoryNotFoundException => new ErrorVba(76),
            UnauthorizedAccessException => new ErrorVba(70),
            IOException => new ErrorVba(57, ex.Message),
            System.Runtime.InteropServices.COMException c => new ErrorVba(c.HResult, c.Message),
            InsufficientExecutionStackException => new ErrorVba(28),
            ArgumentException => new ErrorVba(5, ex.Message),
            _ => new ErrorVba(440, ex.Message),
        };
    }

    private Flujo Instruccion(Instr ins, Marco m)
    {
        _actual = (ins, m.Proc);

        if ((++_pasos & 0x3FF) == 0 && Detener.IsCancellationRequested)
        {
            throw new MacroDetenida();
        }

        switch (ins)
        {
            case SAsignar s:
            {
                var v = Evaluar(s.Valor, m);
                Asignar(s.Destino, s.EsSet ? v : ValorLet(v), s.EsSet, m, s.EsSet ? null : v);
                return Flujo.Normal;
            }

            case SLlamar s:
                Llamada(s.Objetivo, s.Args, m, true);
                return Flujo.Normal;

            case SSi s:
                foreach (var (c, cuerpo) in s.Ramas)
                {
                    if (Condicion(c, m))
                    {
                        return Ejecutar(cuerpo, m);
                    }
                }

                return s.Sino is null ? Flujo.Normal : Ejecutar(s.Sino, m);

            case SPara s:
                return Para(s, m);

            case SParaCada s:
                return ParaCada(s, m);

            case SHacer s:
                return Hacer(s, m);

            case SSeleccionar s:
                return Seleccionar(s, m);

            case SCon s:
                m.Con.Add(Evaluar(s.Objeto, m));

                try
                {
                    return Ejecutar(s.Cuerpo, m);
                }
                finally
                {
                    m.Con.RemoveAt(m.Con.Count - 1);
                }

            case SSalir s:
                return s.Que.ToLowerInvariant() switch
                {
                    "for" => Flujo.SalirFor,
                    "do" => Flujo.SalirDo,
                    _ => Flujo.SalirProc,
                };

            case SIrA s:
                m.Salto = s.Etiqueta;
                return Flujo.Salto;

            case SEtiqueta:
            case SDeclarar:
            case SConstante:
                return Flujo.Normal;

            case SEnError s:
                Err.Limpiar();

                if (s.Modo == ModoEnError.Reiniciar)
                {
                    m.EnManejador = false;
                }
                else
                {
                    m.Modo = s.Modo;
                    m.EtiquetaDeError = s.Etiqueta;
                }

                return Flujo.Normal;

            case SReanudar s:
                if (s.Etiqueta is null)
                {
                    throw new NoSoportadoEnCadLink(s.Siguiente ? "Resume Next" : "Resume");
                }

                m.EnManejador = false;
                Err.Limpiar();
                m.Salto = s.Etiqueta;
                return Flujo.Salto;

            case SRedim s:
                Redim(s, m);
                return Flujo.Normal;

            case SBorrarArreglos s:
                foreach (var e in s.Arreglos)
                {
                    Borrar(e, m);
                }

                return Flujo.Normal;

            case SAbrirArchivo s:
                Abrir(s, m);
                return Flujo.Normal;

            case SImprimirArchivo s:
                Imprimir(s, m);
                return Flujo.Normal;

            case SCerrarArchivo s:
                if (s.Numeros.Count == 0)
                {
                    CerrarArchivos();
                }

                foreach (var e in s.Numeros)
                {
                    var n = Vba.ALong(Evaluar(e, m));

                    if (_archivos.Remove(n, out var w))
                    {
                        w.Dispose();
                    }
                }

                return Flujo.Normal;

            case SDepurar s:
                if (s.Partes.Count > 0)
                {
                    Anotar(Unir(s.Partes.Select(p => Evaluar(p, m))));
                }

                return Flujo.Normal;

            case STerminar:
                throw new FinDeMacro();

            default:
                throw new NoSoportadoEnCadLink(ins.GetType().Name);
        }
    }

    private bool Condicion(Expr c, Marco m)
    {
        var v = Vba.Simple(Evaluar(c, m));
        return v is not Nulo && Vba.ABooleano(v);
    }

    /// <summary>Asignar sin Set: un objeto con valor por omision (una celda) da su valor.</summary>
    private static object? ValorLet(object? v) => v is IObjetoVba { TienePorOmision: true } ? Vba.Simple(v) : v;

    private Flujo Para(SPara s, Marco m)
    {
        var v = VariableDeDestino(s.Variable, m);
        var desde = Vba.Simple(Evaluar(s.Desde, m));
        var hasta = Vba.ADouble(Evaluar(s.Hasta, m));
        var paso = s.Paso is null ? 1 : Vba.Simple(Evaluar(s.Paso, m));
        var p = Vba.ADouble(paso);
        Poner(v, desde, false);

        while (true)
        {
            var actual = Vba.ADouble(v.Valor);

            if (p >= 0 ? actual > hasta : actual < hasta)
            {
                break;
            }

            var f = Ejecutar(s.Cuerpo, m);

            if (f == Flujo.SalirFor)
            {
                break;
            }

            if (f != Flujo.Normal)
            {
                return f;
            }

            Poner(v, Vba.Operar(Operador.Mas, v.Valor, paso, false), false);
        }

        return Flujo.Normal;
    }

    private Flujo ParaCada(SParaCada s, Marco m)
    {
        var col = Evaluar(s.Coleccion, m);
        IEnumerable<object?> elementos = col switch
        {
            ArregloVba a => a.Datos.ToArray(),
            IRecorribleVba e => e.Elementos().ToList(),
            ObjetoExterno x => Puente.Elementos(x).ToList(),
            Nada => throw new ErrorVba(91),
            _ => throw new ErrorVba(92, "For Each solo recorre colecciones y arreglos"),
        };

        var v = VariableDeDestino(s.Variable, m);

        foreach (var x in elementos)
        {
            Poner(v, x, Vba.EsObjeto(x));
            var f = Ejecutar(s.Cuerpo, m);

            if (f == Flujo.SalirFor)
            {
                break;
            }

            if (f != Flujo.Normal)
            {
                return f;
            }
        }

        return Flujo.Normal;
    }

    private Flujo Hacer(SHacer s, Marco m)
    {
        while (true)
        {
            if (s.CondicionAntes is not null)
            {
                var c = Condicion(s.CondicionAntes, m);

                if (s.AntesEsHasta ? c : !c)
                {
                    break;
                }
            }

            var f = Ejecutar(s.Cuerpo, m);

            if (f == Flujo.SalirDo)
            {
                break;
            }

            if (f != Flujo.Normal)
            {
                return f;
            }

            if (s.CondicionDespues is not null)
            {
                var c = Condicion(s.CondicionDespues, m);

                if (s.DespuesEsHasta ? c : !c)
                {
                    break;
                }
            }

            if ((++_pasos & 0x3FF) == 0 && Detener.IsCancellationRequested)
            {
                throw new MacroDetenida();
            }
        }

        return Flujo.Normal;
    }

    private Flujo Seleccionar(SSeleccionar s, Marco m)
    {
        var v = Vba.Simple(Evaluar(s.Valor, m));
        var texto = m.Modulo.CompararTexto;

        foreach (var (clausulas, cuerpo) in s.Casos)
        {
            foreach (var c in clausulas)
            {
                var ok = c.Tipo switch
                {
                    TipoClausula.Igual => Vba.Comparar(v, Evaluar(c.A, m), texto) == 0,
                    TipoClausula.Intervalo => Vba.Comparar(v, Evaluar(c.A, m), texto) >= 0 && Vba.Comparar(v, Evaluar(c.B!, m), texto) <= 0,
                    _ => Vba.Operar(c.Op, v, Evaluar(c.A, m), texto) is true,
                };

                if (ok)
                {
                    return Ejecutar(cuerpo, m);
                }
            }
        }

        return s.Sino is null ? Flujo.Normal : Ejecutar(s.Sino, m);
    }

    private Variable VariableDeDestino(Expr e, Marco m)
    {
        if (e is ENombre n && VariableDe(n, m) is { } v)
        {
            return v;
        }

        throw new NoSoportadoEnCadLink("un For cuya variable no es una variable simple");
    }

    private void Redim(SRedim s, Marco m)
    {
        foreach (var (destino, dims, tipoClausula) in s.Arreglos)
        {
            var limites = Limites(dims, m);

            if (destino is ENombre n)
            {
                var v = VariableDe(n, m) ?? throw new ErrorVba(13, $"«{n.Nombre}» no es un arreglo.");

                if (v.Fijo)
                {
                    throw new ErrorVba(10);
                }

                var tipo = tipoClausula is not null ? TipoDe(tipoClausula, m.Modulo) : v.EsArreglo ? v.Tipo : TipoVba.Variant;
                var nuevo = NuevoArreglo(limites, tipo, tipoClausula ?? v.Clase, m.Modulo);

                if (s.ConservarDatos && v.Valor is ArregloVba viejo && viejo.Dimensiones > 0)
                {
                    Preservar(viejo, nuevo);
                }

                v.Valor = nuevo;

                if (v.Tipo != TipoVba.Variant)
                {
                    v.EsArreglo = true;
                }

                continue;
            }

            if (destino is EMiembro mb)
            {
                var obj = mb.Objeto is null ? Con(m) : Evaluar(mb.Objeto, m);

                if (obj is RegistroVba r && r.Indices.TryGetValue(mb.Nombre, out var k))
                {
                    var campo = r.Tipo.CamposDelTipo[k];
                    var tipo = TipoDe(tipoClausula ?? campo.Tipo, m.Modulo);
                    var nuevo = NuevoArreglo(limites, tipo, tipoClausula ?? campo.Tipo, m.Modulo);

                    if (s.ConservarDatos && r.Valores[k] is ArregloVba viejo && viejo.Dimensiones > 0)
                    {
                        Preservar(viejo, nuevo);
                    }

                    r.Valores[k] = nuevo;
                    continue;
                }
            }

            throw new NoSoportadoEnCadLink("ReDim de algo que no es una variable o un campo");
        }
    }

    /// <summary>ReDim Preserve: los elementos que caben en los limites nuevos se quedan.</summary>
    private static void Preservar(ArregloVba viejo, ArregloVba nuevo)
    {
        if (viejo.Dimensiones != nuevo.Dimensiones)
        {
            throw new ErrorVba(9);
        }

        var d = viejo.Dimensiones;
        var idx = new int[d];

        for (var p = 0; p < viejo.Datos.Length; p++)
        {
            var resto = p;
            var dentro = true;

            for (var k = 0; k < d; k++)
            {
                idx[k] = viejo.Inferior[k] + (resto % viejo.Largo[k]);
                resto /= viejo.Largo[k];

                if (idx[k] < nuevo.Inferior[k] || idx[k] > nuevo.Superior(k))
                {
                    dentro = false;
                }
            }

            if (dentro)
            {
                nuevo.Datos[nuevo.Posicion(idx)] = viejo.Datos[p];
            }
        }
    }

    private void Borrar(Expr e, Marco m)
    {
        if (e is not ENombre n || VariableDe(n, m) is not { } v)
        {
            throw new NoSoportadoEnCadLink("Erase de algo que no es una variable");
        }

        if (v.Valor is ArregloVba a)
        {
            if (v.Fijo)
            {
                var ini = Vba.Inicial(a.Tipo);

                for (var i = 0; i < a.Datos.Length; i++)
                {
                    a.Datos[i] = a.Tipo == TipoVba.Variant ? null : ini;
                }
            }
            else
            {
                v.Valor = ArregloVacio(a.Tipo, a.Clase);
            }
        }
    }

    private void Abrir(SAbrirArchivo s, Marco m)
    {
        var ruta = Vba.ACadena(Evaluar(s.Ruta, m));
        var n = Vba.ALong(Evaluar(s.Numero, m));

        if (_archivos.ContainsKey(n))
        {
            throw new ErrorVba(55);
        }

        var modo = s.Modo.ToLowerInvariant();

        if (modo is not ("output" or "append"))
        {
            throw new NoSoportadoEnCadLink($"Open ... For {s.Modo}");
        }

        try
        {
            _archivos[n] = new StreamWriter(ruta, modo == "append", Encoding.GetEncoding(1252));
        }
        catch (DirectoryNotFoundException)
        {
            throw new ErrorVba(76);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ErrorVba(70);
        }
        catch (IOException ex)
        {
            throw new ErrorVba(75, ex.Message);
        }
    }

    private void Imprimir(SImprimirArchivo s, Marco m)
    {
        var n = Vba.ALong(Evaluar(s.Numero, m));

        if (!_archivos.TryGetValue(n, out var w))
        {
            throw new ErrorVba(52);
        }

        var sb = new StringBuilder();

        for (var i = 0; i < s.Partes.Count; i++)
        {
            var v = Vba.Simple(Evaluar(s.Partes[i], m));

            // Print # escribe los numeros con un espacio para el signo y otro detras.
            if (Vba.EsNumero(v) && v is not bool)
            {
                var t = Vba.ACadena(v);
                sb.Append(t.StartsWith('-') ? t + " " : " " + t + " ");
            }
            else
            {
                sb.Append(v is Nulo ? "Null" : Vba.ACadena(v));
            }

            if (s.Separadores[i] == ',')
            {
                var col = sb.Length - (sb.ToString().LastIndexOf('\n') + 1);
                sb.Append(' ', 14 - (col % 14));
            }
        }

        if (s.Partes.Count == 0 || s.Separadores[^1] == '\0')
        {
            sb.Append("\r\n");
        }

        w.Write(sb.ToString());
    }

    // ------------------------------------------------------------------ expresiones

    private object? Evaluar(Expr e, Marco m)
    {
        switch (e)
        {
            case ELiteral l:
                return l.Valor;
            case ENombre n:
                return ValorDeNombre(n, m);
            case EMiembro mb:
                return Llamada(mb, new List<ArgDeLlamada>(), m, false);
            case EIndice ix:
                return Llamada(ix.Objeto, ix.Args, m, false);
            case EBinaria b:
            {
                var a = Evaluar(b.A, m);
                var c = Evaluar(b.B, m);
                return Vba.Operar(b.Op, a, c, m.Modulo.CompararTexto);
            }

            case EUnaria u:
                return u.Op == Operador.Not ? Vba.No(Evaluar(u.A, m)) : Vba.Negar(Evaluar(u.A, m));
            case EParentesis p:
                return Evaluar(p.A, m);
            case ENuevo nv:
                return Nuevo(nv.Clase);
            case ETipoDe t:
                return EsDeTipo(Evaluar(t.A, m), t.Tipo);
            default:
                throw new NoSoportadoEnCadLink(e.GetType().Name);
        }
    }

    private object? ValorDeNombre(ENombre n, Marco m)
    {
        switch (Resolver(n, m))
        {
            case ELugar l:
                return Leer(m.Lugares[l.Indice]);
            case ERetorno:
                return m.Retorno!.Valor;
            case EVariable v:
                return Leer(v.V);
            case EConstante c:
                return ValorDeConstante(c.C);
            case EProc p:
                return LlamarConValores(p.P, ArgsVba.Ninguno);
            case EModulo mo:
                return ObjetoDe(mo.M);
            case EYo:
                return Yo(m);
            case EErr:
                return Err;
            case EMiembroYo y:
                return Yo(m).Leer(y.Nombre, ArgsVba.Ninguno);
            case EFijo f:
                return f.V;
            case EFuncion f:
                return Biblioteca.Llamar(this, f.Nombre, ArgsVba.Ninguno, m.Modulo);
            case EExcel x:
                return Excel!.Leer(x.Nombre, ArgsVba.Ninguno);
            default:
                return VariableDe(n, m)!.Valor;
        }
    }

    private IObjetoVba Yo(Marco m) =>
        m.Yo ?? ObjetoDelModulo?.Invoke(m.Modulo.Nombre) ?? throw new ErrorVba(91, "Me solo vale en el módulo de una hoja o del libro.");

    private static object? Con(Marco m) =>
        m.Con.Count > 0 ? m.Con[^1] : throw new ErrorVba(91, "Variable de objeto o bloque With no establecido");

    /// <summary>Una llamada o un indice: «Foo a, b», «x(3)», «ws.Cells(1, 2)», «Módulo7.Macro1».</summary>
    private object? Llamada(Expr objetivo, List<ArgDeLlamada> args, Marco m, bool comoInstruccion)
    {
        switch (objetivo)
        {
            case ENombre n:
            {
                switch (Resolver(n, m))
                {
                    case EProc p:
                    {
                        var a = ValoresConRegreso(args, m, out var regreso);
                        var r = LlamarConValores(p.P, a);
                        Regresar(regreso);
                        return r;
                    }

                    case EFuncion f:
                        return Biblioteca.Llamar(this, f.Nombre, ValoresDeArgs(args, m), m.Modulo);
                    case EExcel x:
                        return Excel!.Leer(x.Nombre, ValoresDeArgs(args, m));
                    case EMiembroYo y:
                        return Yo(m).Leer(y.Nombre, ValoresDeArgs(args, m));
                    case ERetorno when m.Proc!.Parametros.Count > 0 && args.Count > 0:
                    {
                        var a = ValoresConRegreso(args, m, out var regreso);
                        var r = LlamarConValores(m.Proc, a);
                        Regresar(regreso);
                        return r;
                    }

                    default:
                    {
                        var v = ValorDeNombre(n, m);
                        return args.Count == 0 ? v : Indexar(v, ValoresDeArgs(args, m));
                    }
                }
            }

            case EMiembro mb:
            {
                var obj = mb.Objeto is null ? Con(m) : Evaluar(mb.Objeto, m);

                if (obj is ObjetoExterno or ModuloComoObjeto)
                {
                    var a = ValoresConRegreso(args, m, out var regreso);
                    var r = Miembro(obj, mb.Nombre, a);
                    Regresar(regreso);
                    return r;
                }

                return Miembro(obj, mb.Nombre, ValoresDeArgs(args, m));
            }

            default:
            {
                var v = Evaluar(objetivo, m);
                return args.Count == 0 ? v : Indexar(v, ValoresDeArgs(args, m));
            }
        }
    }

    internal object? Miembro(object? obj, string nombre, ArgsVba args)
    {
        switch (obj)
        {
            case IObjetoVba o:
                return o.Leer(nombre, args);
            case RegistroVba r:
            {
                var campo = Campo(r, nombre);
                return args.Count == 0 ? campo : Indexar(campo, args);
            }

            case ObjetoExterno x:
                return Puente.LeerSinTipo(x, nombre, args);
            case Nada:
                throw new ErrorVba(91);
            default:
                throw new ErrorVba(424);
        }
    }

    private static object? Campo(RegistroVba r, string nombre) =>
        r.Indices.TryGetValue(nombre, out var i) ? r.Valores[i] : throw new ErrorVba(438, $"El tipo {r.Tipo.Nombre} no tiene «{nombre}».");

    internal object? Indexar(object? v, ArgsVba args)
    {
        switch (v)
        {
            case ArregloVba a:
                return a.Datos[a.Posicion(Indices(args))];
            case IObjetoVba o:
                return o.Leer(string.Empty, args);
            case ObjetoExterno x:
                return Puente.Leer(x, string.Empty, args);
            case Nada:
                throw new ErrorVba(91);
            default:
                throw new ErrorVba(13);
        }
    }

    private static int[] Indices(ArgsVba args)
    {
        var idx = new int[args.Count];

        for (var i = 0; i < idx.Length; i++)
        {
            idx[i] = Vba.ALong(args[i]);
        }

        return idx;
    }

    /// <param name="crudo">
    /// Lo que dio la expresion antes de tomar su valor por omision: un objeto de Excel que recibe objetos sin Set
    /// (IRecibeObjetos: «serie.Values = ws.Range(...)» guarda el rango, no sus valores, como en Excel) lo recibe asi.
    /// </param>
    private void Asignar(Expr destino, object? valor, bool conSet, Marco m, object? crudo = null)
    {
        switch (destino)
        {
            case ENombre n:
            {
                switch (Resolver(n, m))
                {
                    case EExcel x:
                        Excel!.Escribir(x.Nombre, ArgsVba.Ninguno, valor);
                        return;
                    case EMiembroYo y:
                        Yo(m).Escribir(y.Nombre, ArgsVba.Ninguno, valor);
                        return;
                    case EErr:
                        Err.Escribir(string.Empty, ArgsVba.Ninguno, valor);
                        return;
                }

                var v = VariableDe(n, m) ?? throw new ErrorVba(5, $"No se puede asignar a «{n.Nombre}».");
                Poner(v, valor, conSet);
                return;
            }

            case EMiembro mb:
            {
                var obj = mb.Objeto is null ? Con(m) : Evaluar(mb.Objeto, m);
                AsignarMiembro(obj, mb.Nombre, ArgsVba.Ninguno, obj is IRecibeObjetos && crudo is IObjetoVba ? crudo : valor, conSet);
                return;
            }

            case EIndice ix:
            {
                if (ix.Objeto is ENombre n)
                {
                    var en = Resolver(n, m);

                    switch (en)
                    {
                        case EExcel x:
                            Excel!.Escribir(x.Nombre, ValoresDeArgs(ix.Args, m), valor);
                            return;
                        case EMiembroYo y:
                            Yo(m).Escribir(y.Nombre, ValoresDeArgs(ix.Args, m), valor);
                            return;
                        case EProc or EFuncion:
                            throw new ErrorVba(5, $"No se puede asignar a «{n.Nombre}(...)».");
                    }

                    var contenedor = VariableDe(n, m) is { } v ? Leer(v) : ValorDeNombre(n, m);
                    PonerElemento(contenedor, ValoresDeArgs(ix.Args, m), valor, conSet);
                    return;
                }

                if (ix.Objeto is EMiembro mb)
                {
                    var obj = mb.Objeto is null ? Con(m) : Evaluar(mb.Objeto, m);
                    var args = ValoresDeArgs(ix.Args, m);

                    if (obj is RegistroVba r)
                    {
                        PonerElemento(Campo(r, mb.Nombre), args, valor, conSet);
                        return;
                    }

                    AsignarMiembro(obj, mb.Nombre, args, valor, conSet);
                    return;
                }

                PonerElemento(Evaluar(ix.Objeto, m), ValoresDeArgs(ix.Args, m), valor, conSet);
                return;
            }

            default:
                throw new ErrorVba(5, "No se puede asignar a eso.");
        }
    }

    private void AsignarMiembro(object? obj, string nombre, ArgsVba args, object? valor, bool conSet)
    {
        switch (obj)
        {
            case IObjetoVba o:
                o.Escribir(nombre, args, valor);
                return;
            case RegistroVba r:
            {
                if (!r.Indices.TryGetValue(nombre, out var i))
                {
                    throw new ErrorVba(438, $"El tipo {r.Tipo.Nombre} no tiene «{nombre}».");
                }

                var t = r.TiposDeCampo[i];
                r.Valores[i] = t switch
                {
                    TipoVba.Variant => conSet ? valor : Vba.CopiaDeValor(valor),
                    TipoVba.Object => valor ?? Nada.Valor,
                    TipoVba.Registro => Vba.CopiaDeValor(valor),
                    _ => Vba.Convertir(valor, t),
                };
                return;
            }

            case ObjetoExterno x:
                Puente.Escribir(x, nombre, args, valor);
                return;
            case Nada:
                throw new ErrorVba(91);
            default:
                throw new ErrorVba(424);
        }
    }

    private void PonerElemento(object? contenedor, ArgsVba args, object? valor, bool conSet)
    {
        switch (contenedor)
        {
            case ArregloVba a:
            {
                var pos = a.Posicion(Indices(args));
                a.Datos[pos] = a.Tipo switch
                {
                    TipoVba.Variant => conSet ? valor : Vba.CopiaDeValor(valor),
                    TipoVba.Object => valor ?? Nada.Valor,
                    TipoVba.Registro => Vba.CopiaDeValor(valor),
                    _ => Vba.Convertir(valor, a.Tipo),
                };
                return;
            }

            case IObjetoVba o:
                o.Escribir(string.Empty, args, valor);
                return;
            case ObjetoExterno x:
                Puente.Escribir(x, "Item", args, valor);
                return;
            case Nada:
                throw new ErrorVba(91);
            default:
                throw new ErrorVba(13);
        }
    }

    /// <summary>Los argumentos ya calculados (las variables van tambien como referencia).</summary>
    private ArgsVba ValoresDeArgs(List<ArgDeLlamada> args, Marco m)
    {
        if (args.Count == 0)
        {
            return ArgsVba.Ninguno;
        }

        var valores = new object?[args.Count];
        var nombres = new string?[args.Count];
        Variable?[]? refs = null;

        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            nombres[i] = a.Nombre;

            if (a.Valor is null)
            {
                valores[i] = Ausente.Valor;
                continue;
            }

            if (a.Valor is ENombre n && EsVariable(n, m) is { } v)
            {
                valores[i] = Leer(v);
                refs ??= new Variable?[args.Count];
                refs[i] = v;
                continue;
            }

            valores[i] = Evaluar(a.Valor, m);
        }

        return new ArgsVba(valores, nombres, refs);
    }

    /// <summary>
    /// Como Argumentos, y ademas los elementos de un arreglo o campos de un registro van por
    /// referencia (se copian de vuelta al terminar), como VBA los pasa ByRef.
    /// </summary>
    private ArgsVba ValoresConRegreso(List<ArgDeLlamada> args, Marco m, out List<Action>? regreso)
    {
        regreso = null;

        if (args.Count == 0)
        {
            return ArgsVba.Ninguno;
        }

        var valores = new object?[args.Count];
        var nombres = new string?[args.Count];
        var refs = new Variable?[args.Count];

        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            nombres[i] = a.Nombre;

            switch (a.Valor)
            {
                case null:
                    valores[i] = Ausente.Valor;
                    continue;
                case ENombre n when EsVariable(n, m) is { } v:
                    valores[i] = Leer(v);
                    refs[i] = v;
                    continue;
                case EIndice ix when ix.Objeto is ENombre n2 && EsVariable(n2, m) is { Valor: ArregloVba arr }:
                {
                    var pos = arr.Posicion(Indices(ValoresDeArgs(ix.Args, m)));
                    var temp = new Variable(arr.Datos[pos]);
                    valores[i] = temp.Valor;
                    refs[i] = temp;
                    (regreso ??= new List<Action>()).Add(() => arr.Datos[pos] = arr.Tipo is TipoVba.Variant or TipoVba.Object ? temp.Valor : Vba.Convertir(temp.Valor, arr.Tipo));
                    continue;
                }

                case EMiembro { Objeto: not null } mb:
                {
                    var obj = Evaluar(mb.Objeto, m);

                    if (obj is RegistroVba r && r.Indices.TryGetValue(mb.Nombre, out var k))
                    {
                        var temp = new Variable(r.Valores[k]) { Tipo = r.TiposDeCampo[k] };
                        valores[i] = temp.Valor;
                        refs[i] = temp;
                        (regreso ??= new List<Action>()).Add(() => r.Valores[k] = temp.Valor);
                        continue;
                    }

                    valores[i] = Miembro(obj, mb.Nombre, ArgsVba.Ninguno);
                    continue;
                }

                default:
                    valores[i] = Evaluar(a.Valor, m);
                    continue;
            }
        }

        return new ArgsVba(valores, nombres, refs);
    }

    private static void Regresar(List<Action>? regreso)
    {
        if (regreso is null)
        {
            return;
        }

        foreach (var r in regreso)
        {
            r();
        }
    }

    /// <summary>La variable de un nombre si es una variable (no una constante ni un procedimiento).</summary>
    private Variable? EsVariable(ENombre n, Marco m) => Resolver(n, m) switch
    {
        ELugar l => m.Lugares[l.Indice],
        EVariable v => v.V,
        EImplicita => VariableDe(n, m),
        _ => null,
    };

    // ------------------------------------------------------------------ objetos nuevos

    internal object Nuevo(string clase)
    {
        switch (clase.ToLowerInvariant())
        {
            case "collection":
            case "vba.collection":
                return new ColeccionVba();
            case "dictionary":
            case "scripting.dictionary":
                return new DiccionarioVba();
            case "regexp":
            case "vbscript.regexp":
                return new ExpresionRegularVba();
        }

        if (Anfitrion.Crear(clase) is { } x)
        {
            return x;
        }

        // La API de ETABS o SAP2000 sin el programa instalado: el mismo error que daria VBA, para
        // que la macro diga lo suyo («No se encontró ETABS abierto»).
        if (EsDeCsi(clase))
        {
            throw new ErrorVba(429, $"El componente ActiveX no puede crear el objeto ({clase}): no se encontró la librería de la API (¿está instalado ETABS o SAP2000?).");
        }

        throw new NoSoportadoEnCadLink($"New {clase}");
    }

    private static bool EsDeCsi(string clase) =>
        clase.StartsWith("ETABSv1.", StringComparison.OrdinalIgnoreCase) || clase.StartsWith("SAP2000v1.", StringComparison.OrdinalIgnoreCase)
        || clase.StartsWith("CSI.", StringComparison.OrdinalIgnoreCase) || clase.StartsWith("ETABS", StringComparison.OrdinalIgnoreCase);

    internal object CrearObjeto(string clase)
    {
        switch (clase.Trim().ToLowerInvariant())
        {
            case "scripting.dictionary":
                return new DiccionarioVba();
            case "vbscript.regexp":
                return new ExpresionRegularVba();
            case "wscript.shell":
                return new ShellVba();
            case "word.application":
                // El Word de CadLink (WordDeCadLink.cs): el documento se escribe con el generador de la memoria, sin Word.
                return new WordVba(Excel as ExcelVba);
            case "cadlink.diseno":
                // El motor de diseño de CadLink, para los módulos de CadLink (DisenoVba): no es de Excel ni del anfitrión.
                return new DisenoVba();
            case "cadlink.copias":
                // Las copias del libro que hacen los botones de CadLink (CopiasVba): dónde van lo dice el anfitrión.
                return new CopiasVba(Excel as ExcelVba, Anfitrion);
            case "cadlink.desplazamientos":
                // Lo que lee de ETABS o SAP2000 el boton de DESPLAZAMIENTOS HORIZONTALES (DesplazamientosVba): se guarda en la parte de CadLink.
                return new DesplazamientosVba(Excel as ExcelVba);
            case "cadlink.secciones":
                // Las secciones y los espesores del modelo para la vista «Extruido» (SeccionesVba, ronda 23): se guardan en la parte de CadLink.
                return new SeccionesVba(Excel as ExcelVba);
            case "cadlink.losas":
                // Las losas, sus cargas y sus apoyos para el diseño por lotes (LosasVba, ronda 27): se guardan en la parte de CadLink.
                return new LosasVba(Excel as ExcelVba);
        }

        if (Anfitrion.Crear(clase.Trim()) is { } x)
        {
            return x;
        }

        var c = clase.Trim().ToLowerInvariant();

        if (c.StartsWith("word.", StringComparison.Ordinal) || c.StartsWith("excel.", StringComparison.Ordinal)
            || c.StartsWith("powerpoint.", StringComparison.Ordinal) || c.StartsWith("scripting.filesystemobject", StringComparison.Ordinal))
        {
            throw new NoSoportadoEnCadLink($"CreateObject(\"{clase}\")");
        }

        throw new ErrorVba(429);
    }

    internal object ObtenerObjeto(string? ruta, string? clase)
    {
        if (Anfitrion.Obtener(ruta, clase) is { } x)
        {
            return x;
        }

        if (clase is not null && (clase.StartsWith("Word.", StringComparison.OrdinalIgnoreCase) || clase.StartsWith("Excel.", StringComparison.OrdinalIgnoreCase)))
        {
            throw new NoSoportadoEnCadLink($"GetObject(, \"{clase}\")");
        }

        throw new ErrorVba(429);
    }

    private bool EsDeTipo(object? v, string tipo)
    {
        var t = tipo.StartsWith("Excel.", StringComparison.OrdinalIgnoreCase) ? tipo[6..] : tipo;

        if (v is ObjetoExterno x)
        {
            return Anfitrion.Tipo(tipo) is { } tt ? tt.IsInstanceOfType(x.Real) : string.Equals(x.NombreDeTipo, t, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(t, "Object", StringComparison.OrdinalIgnoreCase))
        {
            return v is IObjetoVba or ObjetoExterno;
        }

        return v is IObjetoVba o && string.Equals(o.Tipo, t, StringComparison.OrdinalIgnoreCase);
    }
}
