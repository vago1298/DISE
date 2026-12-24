using System.Globalization;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LEER UN MODULO DE VBA
//
//  Convierte las palabras de un modulo (Lexico) en su arbol (Sintaxis), con las mismas reglas
//  del editor de VBA:
//    - una instruccion termina al final del renglon o en «:»;
//    - «Nombre:» al principio de un renglon es una etiqueta (para GoTo y On Error GoTo);
//    - «If c Then x = 1 Else x = 2» en un solo renglon es un If de un renglon; si despues del
//      Then no hay nada, es un If de bloque que cierra con End If;
//    - en una instruccion, «Foo (x), y» pasa «(x)» como primer argumento (el parentesis lleva
//      espacio delante), mientras que «ws.Cells(1, 2).Value = 5» indexa. El editor de VBA
//      escribe asi el codigo, y asi se distinguen sin saber todavia que es «Foo»;
//    - la precedencia de los operadores es la de VBA: ^, negativo, * /, \, Mod, + -, &,
//      comparaciones (= <> < > <= >= Like Is), Not, And, Or, Xor, Eqv, Imp.
//  Lo que no se sabe correr (Declare, Property, clases) se anota en ModuloVba.NoSoportado y el
//  resto del modulo se lee igual: los botones que no lo usan corren en CadLink.
// ============================================================================

public static class Analizador
{
    /// <summary>Lee el codigo de un modulo. Lanza ErrorDeSintaxis si algo no se entiende.</summary>
    public static ModuloVba Leer(string nombre, string codigo, bool esDocumento)
    {
        var m = new ModuloVba { Nombre = nombre, EsDocumento = esDocumento };
        new LectorVba(Lexico.Partir(codigo), m).Modulo();
        return m;
    }

    /// <summary>Quita el tipo pegado al nombre («Trim$» es «Trim», «n&» es «n») y dice cual era.</summary>
    internal static string SinSufijo(string nombre, out char sufijo)
    {
        sufijo = '\0';

        if (nombre.Length > 1 && nombre[^1] is '$' or '%' or '&' or '!' or '#' or '@')
        {
            sufijo = nombre[^1];
            return nombre[..^1];
        }

        return nombre;
    }

    internal static string? TipoDeSufijo(char sufijo) => sufijo switch
    {
        '$' => "String",
        '%' => "Integer",
        '&' => "Long",
        '!' => "Single",
        '#' => "Double",
        '@' => "Currency",
        _ => null,
    };
}

internal sealed class LectorVba
{
    // Palabras que no pueden ser un nombre suelto en una expresion (despues de un punto si:
    // «.Select», «.End(xlUp)», «.Type»).
    private static readonly HashSet<string> Reservadas = new(StringComparer.OrdinalIgnoreCase)
    {
        "And", "Or", "Not", "Xor", "Eqv", "Imp", "Mod", "Is", "Like", "Then", "Else", "ElseIf", "End", "To", "Step",
        "Each", "In", "Next", "Loop", "Wend", "Until", "Case", "Select", "With", "Exit", "GoTo", "Call", "Dim",
        "ReDim", "Set", "Let", "If", "For", "Do", "On", "Resume", "Sub", "Function", "Property", "Type", "Const",
        "Static", "Private", "Public", "Global", "Preserve", "Erase", "TypeOf", "New", "ByVal", "ByRef", "Optional",
        "ParamArray", "As", "While", "Option", "Declare", "Enum",
    };

    private readonly List<Palabra> _p;
    private readonly ModuloVba _m;
    private int _i;

    public LectorVba(List<Palabra> palabras, ModuloVba modulo)
    {
        _p = palabras;
        _m = modulo;
    }

    private Palabra Actual => _p[_i];

    private Palabra Ver(int k) => _p[Math.Min(_i + k, _p.Count - 1)];

    private bool EsFin => Actual.Tipo == TipoPalabra.Fin;

    private bool FinDeRenglon => Actual.Tipo is TipoPalabra.FinDeInstruccion or TipoPalabra.Fin;

    private bool FinDeInstruccion => FinDeRenglon || Actual.Es(":");

    private bool Es(string t) => Actual.Es(t);

    private bool EsPalabra(string t) => Actual.Tipo == TipoPalabra.Nombre && Actual.Es(t);

    private bool EsFinDe(string bloque) => EsPalabra("End") && Ver(1).Tipo == TipoPalabra.Nombre && Ver(1).Es(bloque);

    private Palabra Tomar() => _p[_i++];

    private bool Saltar(string t)
    {
        if (!Es(t))
        {
            return false;
        }

        _i++;
        return true;
    }

    private void Esperar(string t)
    {
        if (!Saltar(t))
        {
            throw Falla($"se esperaba «{t}»");
        }
    }

    private ErrorDeSintaxis Falla(string mensaje) =>
        new($"{mensaje} (cerca de «{(Actual.Tipo == TipoPalabra.FinDeInstruccion ? "fin del renglón" : Actual.Texto)}»)", Actual.Renglon);

    private void SaltarSeparadores()
    {
        while (Actual.Tipo == TipoPalabra.FinDeInstruccion || Actual.Es(":"))
        {
            _i++;
        }
    }

    private void SaltarRenglon()
    {
        while (!FinDeRenglon)
        {
            _i++;
        }
    }

    private void FinDeLaInstruccion()
    {
        if (!FinDeInstruccion)
        {
            throw Falla("sobra algo al final de la instrucción");
        }
    }

    private bool AlPrincipioDeRenglon => _i == 0 || _p[_i - 1].Tipo == TipoPalabra.FinDeInstruccion;

    // ------------------------------------------------------------------ el modulo

    public void Modulo()
    {
        while (true)
        {
            SaltarSeparadores();

            if (EsFin)
            {
                return;
            }

            if (EsPalabra("Attribute"))
            {
                SaltarRenglon();
                continue;
            }

            if (EsPalabra("Option"))
            {
                Tomar();

                if (EsPalabra("Explicit"))
                {
                    _m.Explicito = true;
                }
                else if (EsPalabra("Base"))
                {
                    Tomar();
                    _m.BaseUno = Actual.Valor is IConvertible c && c.ToInt32(CultureInfo.InvariantCulture) == 1;
                }
                else if (EsPalabra("Compare"))
                {
                    Tomar();
                    _m.CompararTexto = EsPalabra("Text");
                }

                SaltarRenglon();
                continue;
            }

            bool? publico = null;

            if (EsPalabra("Public") || EsPalabra("Global") || EsPalabra("Friend"))
            {
                publico = true;
                Tomar();
            }
            else if (EsPalabra("Private"))
            {
                publico = false;
                Tomar();
            }

            if (EsPalabra("Static") && (Ver(1).Es("Sub") || Ver(1).Es("Function")))
            {
                Tomar();
            }

            if (EsPalabra("Sub") || EsPalabra("Function"))
            {
                Procedimiento(publico ?? true);
                continue;
            }

            if (EsPalabra("Property"))
            {
                _m.NoSoportado.Add($"Property (renglón {Actual.Renglon})");
                SaltarHasta("Property");
                continue;
            }

            if (EsPalabra("Declare"))
            {
                _m.NoSoportado.Add($"Declare (renglón {Actual.Renglon})");
                SaltarRenglon();
                continue;
            }

            if (EsPalabra("Event") || EsPalabra("Implements"))
            {
                _m.NoSoportado.Add($"{Actual.Texto} (renglón {Actual.Renglon})");
                SaltarRenglon();
                continue;
            }

            if (EsPalabra("Type"))
            {
                TipoDelUsuario();
                continue;
            }

            if (EsPalabra("Enum"))
            {
                Enumeracion(publico ?? true);
                continue;
            }

            if (EsPalabra("Const"))
            {
                Tomar();

                foreach (var (n, t, v) in Constantes())
                {
                    _m.Constantes.Add((n, t, v, publico ?? false));
                }

                FinDeLaInstruccion();
                continue;
            }

            if (EsPalabra("Dim") || publico is not null)
            {
                if (EsPalabra("Dim"))
                {
                    Tomar();
                }

                _m.Variables.AddRange(Declaraciones(publico == true));
                FinDeLaInstruccion();
                continue;
            }

            throw Falla("esto no puede ir fuera de un Sub o Function");
        }
    }

    private void SaltarHasta(string bloque)
    {
        while (!EsFin && !EsFinDe(bloque))
        {
            _i++;
        }

        if (!EsFin)
        {
            _i += 2;
        }
    }

    private void Procedimiento(bool publico)
    {
        var renglon = Actual.Renglon;
        var esFuncion = Tomar().Es("Function");
        var nombre = Analizador.SinSufijo(Tomar().Texto, out var sufijo);
        var proc = new Procedimiento { Nombre = nombre, EsFuncion = esFuncion, Publico = publico, Modulo = _m, Renglon = renglon };
        proc.TipoRetorno = Analizador.TipoDeSufijo(sufijo);

        if (Saltar("("))
        {
            if (!Es(")"))
            {
                do
                {
                    proc.Parametros.Add(Parametro());
                }
                while (Saltar(","));
            }

            Esperar(")");
        }

        if (EsPalabra("As"))
        {
            Tomar();
            proc.TipoRetorno = NombreDeTipo();

            if (Saltar("("))
            {
                Esperar(")");
                proc.RetornaArreglo = true;
            }
        }

        FinDeLaInstruccion();
        var fin = esFuncion ? "Function" : "Sub";
        proc.Cuerpo = Bloque(() => EsFinDe(fin));
        _i += 2;
        _m.Procedimientos[nombre] = proc;
    }

    private Parametro Parametro()
    {
        var opcional = false;
        var porValor = false;
        var arregloDeParametros = false;

        while (true)
        {
            if (EsPalabra("Optional"))
            {
                opcional = true;
            }
            else if (EsPalabra("ByVal"))
            {
                porValor = true;
            }
            else if (EsPalabra("ByRef"))
            {
                porValor = false;
            }
            else if (EsPalabra("ParamArray"))
            {
                arregloDeParametros = true;
            }
            else
            {
                break;
            }

            Tomar();
        }

        var nombre = Analizador.SinSufijo(Tomar().Texto, out var sufijo);
        string? tipo = Analizador.TipoDeSufijo(sufijo);
        var esArreglo = false;

        if (Saltar("("))
        {
            Esperar(")");
            esArreglo = true;
        }

        if (EsPalabra("As"))
        {
            Tomar();
            tipo = NombreDeTipo();
        }

        Expr? porOmision = null;

        if (Saltar("="))
        {
            porOmision = Expresion();
        }

        return new Parametro(nombre, porValor, opcional || arregloDeParametros, porOmision, tipo, esArreglo || arregloDeParametros, arregloDeParametros);
    }

    /// <summary>«Long», «String», «ETABSv1.cSapModel», «Scripting.Dictionary»...</summary>
    private string NombreDeTipo()
    {
        var t = Tomar();

        if (t.Tipo != TipoPalabra.Nombre)
        {
            throw Falla("se esperaba un tipo");
        }

        var nombre = t.Texto;

        while (Es(".") && Ver(1).Tipo == TipoPalabra.Nombre)
        {
            Tomar();
            nombre += "." + Tomar().Texto;
        }

        // String * 10
        if (Es("*"))
        {
            Tomar();
            Expresion();
        }

        return nombre;
    }

    private void TipoDelUsuario()
    {
        Tomar();
        var tipo = new TipoDefinido { Nombre = Tomar().Texto };
        SaltarRenglon();

        while (true)
        {
            SaltarSeparadores();

            if (EsFin)
            {
                throw Falla("falta End Type");
            }

            if (EsFinDe("Type"))
            {
                _i += 2;
                break;
            }

            tipo.CamposDelTipo.AddRange(Declaraciones(false));
            FinDeLaInstruccion();
        }

        _m.Tipos[tipo.Nombre] = tipo;
    }

    private void Enumeracion(bool publica)
    {
        Tomar();
        Tomar();
        SaltarRenglon();
        var siguiente = 0L;

        while (true)
        {
            SaltarSeparadores();

            if (EsFin)
            {
                throw Falla("falta End Enum");
            }

            if (EsFinDe("Enum"))
            {
                _i += 2;
                break;
            }

            var r = Actual.Renglon;
            var nombre = Tomar().Texto;
            Expr valor;

            if (Saltar("="))
            {
                valor = Expresion();
            }
            else
            {
                valor = new ELiteral { Valor = (int)siguiente, Renglon = r };
            }

            // Lo que sigue a un valor escrito: si es un numero, ese mas uno.
            siguiente = valor is ELiteral { Valor: IConvertible c } ? c.ToInt64(CultureInfo.InvariantCulture) + 1 : siguiente + 1;
            _m.Constantes.Add((nombre, "Long", valor, publica));
            FinDeLaInstruccion();
        }
    }

    private List<(string Nombre, string? Tipo, Expr Valor)> Constantes()
    {
        var res = new List<(string, string?, Expr)>();

        do
        {
            var nombre = Analizador.SinSufijo(Tomar().Texto, out var sufijo);
            var tipo = Analizador.TipoDeSufijo(sufijo);

            if (EsPalabra("As"))
            {
                Tomar();
                tipo = NombreDeTipo();
            }

            Esperar("=");
            res.Add((nombre, tipo, Expresion()));
        }
        while (Saltar(","));

        return res;
    }

    private List<Declaracion> Declaraciones(bool publica)
    {
        var res = new List<Declaracion>();

        do
        {
            if (EsPalabra("WithEvents"))
            {
                Tomar();
            }

            var r = Actual.Renglon;
            var t = Tomar();

            if (t.Tipo != TipoPalabra.Nombre)
            {
                throw Falla("se esperaba el nombre de una variable");
            }

            var d = new Declaracion { Nombre = Analizador.SinSufijo(t.Texto, out var sufijo), Publica = publica, Renglon = r };
            d.Tipo = Analizador.TipoDeSufijo(sufijo);

            if (Saltar("("))
            {
                d.EsArreglo = true;

                if (!Es(")"))
                {
                    d.Dimensiones = Dimensiones();
                }

                Esperar(")");
            }

            if (EsPalabra("As"))
            {
                Tomar();

                if (EsPalabra("New"))
                {
                    Tomar();
                    d.ConNew = true;
                }

                d.Tipo = NombreDeTipo();
            }

            res.Add(d);
        }
        while (Saltar(","));

        return res;
    }

    private List<Dimension> Dimensiones()
    {
        var res = new List<Dimension>();

        do
        {
            var a = Expresion();

            if (EsPalabra("To"))
            {
                Tomar();
                res.Add(new Dimension(a, Expresion()));
            }
            else
            {
                res.Add(new Dimension(null, a));
            }
        }
        while (Saltar(","));

        return res;
    }

    // ------------------------------------------------------------------ instrucciones

    private List<Instr> Bloque(Func<bool> termina)
    {
        var lista = new List<Instr>();

        while (true)
        {
            SaltarSeparadores();

            if (EsFin)
            {
                throw Falla("falta cerrar un bloque (End Sub, End If, Next, Loop...)");
            }

            if (termina())
            {
                return lista;
            }

            if (EsPalabra("Attribute"))
            {
                SaltarRenglon();
                continue;
            }

            var t = Actual;

            // Etiqueta: «Nombre:» (o un numero de renglon) al principio del renglon.
            if (AlPrincipioDeRenglon
                && ((t.Tipo == TipoPalabra.Nombre && Ver(1).Es(":") && !Reservadas.Contains(t.Texto)) || t.Tipo == TipoPalabra.Numero))
            {
                Tomar();

                if (t.Tipo == TipoPalabra.Nombre)
                {
                    Tomar();
                }

                lista.Add(new SEtiqueta { Nombre = t.Texto, Renglon = t.Renglon });
                continue;
            }

            lista.Add(Instruccion());
        }
    }

    /// <summary>Las instrucciones de un If de un renglon (hasta el final del renglon o su Else).</summary>
    private List<Instr> EnElRenglon()
    {
        var lista = new List<Instr>();

        while (true)
        {
            while (Es(":"))
            {
                Tomar();
            }

            if (FinDeRenglon || EsPalabra("Else"))
            {
                return lista;
            }

            lista.Add(Instruccion());
        }
    }

    private Instr Instruccion()
    {
        var t = Actual;
        var r = t.Renglon;

        if (t.Tipo != TipoPalabra.Nombre)
        {
            if (t.Es("."))
            {
                return AsignacionOLlamada(r);
            }

            throw Falla("no se entiende la instrucción");
        }

        switch (t.Texto.ToLowerInvariant())
        {
            case "dim":
            case "static":
            case "private":
            case "public":
                Tomar();
                return Fin(new SDeclarar { Variables = Declaraciones(false), Renglon = r });

            case "const":
                Tomar();
                return Fin(new SConstante { Constantes = Constantes(), Renglon = r });

            case "redim":
                return Redim(r);

            case "set":
            {
                Tomar();
                var destino = Primario(true);
                Esperar("=");
                return Fin(new SAsignar { Destino = destino, Valor = Expresion(), EsSet = true, Renglon = r });
            }

            case "let":
            {
                Tomar();
                var destino = Primario(true);
                Esperar("=");
                return Fin(new SAsignar { Destino = destino, Valor = Expresion(), Renglon = r });
            }

            case "call":
            {
                Tomar();
                var e = Primario(false);
                return Fin(e is EIndice ei ? new SLlamar { Objetivo = ei.Objeto, Args = ei.Args, Renglon = r } : new SLlamar { Objetivo = e, Renglon = r });
            }

            case "if":
                return Si(r);

            case "select":
                return Seleccionar(r);

            case "for":
                return Para(r);

            case "do":
                return Hacer(r);

            case "while":
            {
                Tomar();
                var c = Expresion();
                var cuerpo = Bloque(() => EsPalabra("Wend"));
                Tomar();
                return new SHacer { CondicionAntes = c, Cuerpo = cuerpo, Renglon = r };
            }

            case "with":
            {
                Tomar();
                var o = Expresion();
                var cuerpo = Bloque(() => EsFinDe("With"));
                _i += 2;
                return new SCon { Objeto = o, Cuerpo = cuerpo, Renglon = r };
            }

            case "exit":
                Tomar();
                return Fin(new SSalir { Que = Tomar().Texto, Renglon = r });

            case "goto":
                Tomar();
                return Fin(new SIrA { Etiqueta = Tomar().Texto, Renglon = r });

            case "on":
                return EnError(r);

            case "resume":
            {
                Tomar();
                var s = new SReanudar { Renglon = r };

                if (EsPalabra("Next"))
                {
                    Tomar();
                    s.Siguiente = true;
                }
                else if (!FinDeInstruccion)
                {
                    var et = Tomar().Texto;
                    s.Etiqueta = et == "0" ? null : et;
                }

                return Fin(s);
            }

            case "erase":
            {
                Tomar();
                var s = new SBorrarArreglos { Renglon = r };

                do
                {
                    s.Arreglos.Add(Expresion());
                }
                while (Saltar(","));

                return Fin(s);
            }

            case "open":
                return Abrir(r);

            case "print" when Ver(1).Es("#"):
                return Imprimir(r);

            case "close":
            {
                Tomar();
                var s = new SCerrarArchivo { Renglon = r };

                while (!FinDeInstruccion)
                {
                    Saltar("#");
                    s.Numeros.Add(Expresion());

                    if (!Saltar(","))
                    {
                        break;
                    }
                }

                return Fin(s);
            }

            case "debug" when Ver(1).Es(".") && Ver(2).Es("Print"):
            {
                _i += 3;
                var s = new SDepurar { Renglon = r };

                while (!FinDeInstruccion && !EsPalabra("Else"))
                {
                    if (Es(";") || Es(","))
                    {
                        Tomar();
                        continue;
                    }

                    s.Partes.Add(Expresion());
                }

                return s;
            }

            case "end" when Ver(1).Tipo is TipoPalabra.FinDeInstruccion or TipoPalabra.Fin || Ver(1).Es(":"):
                Tomar();
                return new STerminar { Renglon = r };

            case "stop":
                Tomar();
                return Fin(new SDepurar { Renglon = r });

            case "else":
            case "elseif":
            case "case":
            case "next":
            case "loop":
            case "wend":
            case "end":
                throw Falla($"«{t.Texto}» sin el bloque que cierra");
        }

        return AsignacionOLlamada(r);
    }

    private Instr Fin(Instr i)
    {
        if (!FinDeInstruccion && !EsPalabra("Else"))
        {
            throw Falla("sobra algo al final de la instrucción");
        }

        return i;
    }

    private Instr AsignacionOLlamada(int r)
    {
        var inicio = Primario(true);

        if (Saltar("="))
        {
            return Fin(new SAsignar { Destino = inicio, Valor = Expresion(), Renglon = r });
        }

        if (FinDeInstruccion || EsPalabra("Else"))
        {
            return inicio is EIndice ei
                ? new SLlamar { Objetivo = ei.Objeto, Args = ei.Args, Renglon = r }
                : new SLlamar { Objetivo = inicio, Renglon = r };
        }

        // Llamada con argumentos sin parentesis: «MsgBox "x", vbInformation».
        var args = new List<ArgDeLlamada>();

        while (true)
        {
            Expr? v = null;
            string? nombre = null;

            if (!Es(",") && !FinDeInstruccion && !EsPalabra("Else"))
            {
                if (Actual.Tipo == TipoPalabra.Nombre && Ver(1).Es(":="))
                {
                    nombre = Tomar().Texto;
                    Tomar();
                }

                if (EsPalabra("ByVal"))
                {
                    Tomar();
                }

                v = Expresion();
            }

            args.Add(new ArgDeLlamada(v, nombre));

            if (!Saltar(","))
            {
                break;
            }
        }

        return Fin(new SLlamar { Objetivo = inicio, Args = args, Renglon = r });
    }

    private Instr Redim(int r)
    {
        Tomar();
        var s = new SRedim { Renglon = r };

        if (EsPalabra("Preserve"))
        {
            Tomar();
            s.ConservarDatos = true;
        }

        do
        {
            // El arreglo: un nombre o un campo («datos.valores», «modos(k).v»); el ultimo
            // parentesis son las dimensiones nuevas.
            var rr = Actual.Renglon;
            Expr destino;

            if (Es("."))
            {
                Tomar();
                destino = new EMiembro { Nombre = Tomar().Texto, Renglon = rr };
            }
            else
            {
                destino = new ENombre { Nombre = Analizador.SinSufijo(Tomar().Texto, out _), Renglon = rr };
            }

            while (true)
            {
                if (Es("."))
                {
                    Tomar();
                    destino = new EMiembro { Objeto = destino, Nombre = Tomar().Texto, Renglon = rr };
                    continue;
                }

                if (Es("(") && DespuesDelParentesis().Es("."))
                {
                    Tomar();
                    destino = new EIndice { Objeto = destino, Args = ValoresDeArgs(), Renglon = rr };
                    continue;
                }

                break;
            }

            Esperar("(");
            var dims = Dimensiones();
            Esperar(")");
            string? tipo = null;

            if (EsPalabra("As"))
            {
                Tomar();
                tipo = NombreDeTipo();
            }

            s.Arreglos.Add((destino, dims, tipo));
        }
        while (Saltar(","));

        return Fin(s);
    }

    /// <summary>La palabra que sigue al parentesis que cierra el que esta en la posicion actual.</summary>
    private Palabra DespuesDelParentesis()
    {
        var nivel = 0;

        for (var k = _i; k < _p.Count; k++)
        {
            if (_p[k].Tipo is TipoPalabra.FinDeInstruccion or TipoPalabra.Fin)
            {
                return _p[k];
            }

            if (_p[k].Es("("))
            {
                nivel++;
            }
            else if (_p[k].Es(")") && --nivel == 0)
            {
                return _p[Math.Min(k + 1, _p.Count - 1)];
            }
        }

        return _p[^1];
    }

    private Instr Si(int r)
    {
        Tomar();
        var s = new SSi { Renglon = r };
        var c = Expresion();

        if (!EsPalabra("Then"))
        {
            throw Falla("falta Then");
        }

        Tomar();

        if (!FinDeRenglon)
        {
            // If de un renglon.
            var cuerpo = EnElRenglon();
            s.Ramas.Add((c, cuerpo));

            if (EsPalabra("Else"))
            {
                Tomar();
                s.Sino = EnElRenglon();
            }

            return s;
        }

        var bloque = Bloque(() => EsPalabra("ElseIf") || EsPalabra("Else") || EsFinDe("If"));
        s.Ramas.Add((c, bloque));

        while (true)
        {
            if (EsPalabra("ElseIf"))
            {
                Tomar();
                var c2 = Expresion();

                if (!EsPalabra("Then"))
                {
                    throw Falla("falta Then");
                }

                Tomar();
                s.Ramas.Add((c2, Bloque(() => EsPalabra("ElseIf") || EsPalabra("Else") || EsFinDe("If"))));
                continue;
            }

            if (EsPalabra("Else"))
            {
                Tomar();
                s.Sino = Bloque(() => EsFinDe("If"));
                continue;
            }

            break;
        }

        _i += 2;
        return s;
    }

    private Instr Seleccionar(int r)
    {
        Tomar();

        if (!EsPalabra("Case"))
        {
            throw Falla("falta Case después de Select");
        }

        Tomar();
        var s = new SSeleccionar { Valor = Expresion(), Renglon = r };
        SaltarSeparadores();

        while (EsPalabra("Case"))
        {
            Tomar();

            if (EsPalabra("Else"))
            {
                Tomar();
                s.Sino = Bloque(() => EsPalabra("Case") || EsFinDe("Select"));
                continue;
            }

            var clausulas = new List<Clausula>();

            do
            {
                if (EsPalabra("Is"))
                {
                    Tomar();
                    var op = Comparador(Tomar()) ?? throw Falla("se esperaba una comparación después de Is");
                    clausulas.Add(new Clausula(TipoClausula.Comparacion, Expresion(), null, op));
                }
                else if (Comparador(Actual) is { } op2 && Actual.Tipo == TipoPalabra.Simbolo)
                {
                    Tomar();
                    clausulas.Add(new Clausula(TipoClausula.Comparacion, Expresion(), null, op2));
                }
                else
                {
                    var a = Expresion();

                    if (EsPalabra("To"))
                    {
                        Tomar();
                        clausulas.Add(new Clausula(TipoClausula.Intervalo, a, Expresion(), Operador.Igual));
                    }
                    else
                    {
                        clausulas.Add(new Clausula(TipoClausula.Igual, a, null, Operador.Igual));
                    }
                }
            }
            while (Saltar(","));

            s.Casos.Add((clausulas, Bloque(() => EsPalabra("Case") || EsFinDe("Select"))));
        }

        if (!EsFinDe("Select"))
        {
            throw Falla("falta End Select");
        }

        _i += 2;
        return s;
    }

    private static Operador? Comparador(Palabra p) => p.Texto switch
    {
        "=" => Operador.Igual,
        "<>" => Operador.Distinto,
        "<" => Operador.Menor,
        ">" => Operador.Mayor,
        "<=" => Operador.MenorIgual,
        ">=" => Operador.MayorIgual,
        _ => null,
    };

    private Instr Para(int r)
    {
        Tomar();

        if (EsPalabra("Each"))
        {
            Tomar();
            var v = Primario(true);

            if (!EsPalabra("In"))
            {
                throw Falla("falta In");
            }

            Tomar();
            var col = Expresion();
            var cuerpo = Bloque(() => EsPalabra("Next"));
            CerrarNext();
            return new SParaCada { Variable = v, Coleccion = col, Cuerpo = cuerpo, Renglon = r };
        }

        var s = new SPara { Renglon = r, Variable = Primario(true) };
        Esperar("=");
        s.Desde = Expresion();

        if (!EsPalabra("To"))
        {
            throw Falla("falta To");
        }

        Tomar();
        s.Hasta = Expresion();

        if (EsPalabra("Step"))
        {
            Tomar();
            s.Paso = Expresion();
        }

        s.Cuerpo = Bloque(() => EsPalabra("Next"));
        CerrarNext();
        return s;
    }

    /// <summary>«Next», «Next i»; «Next i, j» cierra dos For: la «, j» se vuelve el Next del de afuera.</summary>
    private void CerrarNext()
    {
        var next = Tomar();

        if (Actual.Tipo == TipoPalabra.Nombre && !EsPalabra("Else"))
        {
            Tomar();
        }

        if (Es(","))
        {
            _p[_i] = new Palabra(TipoPalabra.Nombre, "Next", null, next.Renglon, true);
        }
    }

    private Instr Hacer(int r)
    {
        Tomar();
        var s = new SHacer { Renglon = r };

        if (EsPalabra("While") || EsPalabra("Until"))
        {
            s.AntesEsHasta = Tomar().Es("Until");
            s.CondicionAntes = Expresion();
        }

        s.Cuerpo = Bloque(() => EsPalabra("Loop"));
        Tomar();

        if (EsPalabra("While") || EsPalabra("Until"))
        {
            s.DespuesEsHasta = Tomar().Es("Until");
            s.CondicionDespues = Expresion();
        }

        return Fin(s);
    }

    private Instr EnError(int r)
    {
        Tomar();

        if (!EsPalabra("Error"))
        {
            throw Falla("«On ... GoTo» por numero no se usa en estos libros");
        }

        Tomar();
        var s = new SEnError { Renglon = r };

        if (EsPalabra("Resume"))
        {
            Tomar();

            if (!EsPalabra("Next"))
            {
                throw Falla("falta Next después de On Error Resume");
            }

            Tomar();
            s.Modo = ModoEnError.SiguienteInstruccion;
            return Fin(s);
        }

        if (!EsPalabra("GoTo"))
        {
            throw Falla("se esperaba GoTo o Resume Next");
        }

        Tomar();

        if (Es("-"))
        {
            Tomar();
            Tomar();
            s.Modo = ModoEnError.Reiniciar;
        }
        else if (Actual.Tipo == TipoPalabra.Numero && Actual.Texto == "0")
        {
            Tomar();
            s.Modo = ModoEnError.Ninguno;
        }
        else
        {
            s.Modo = ModoEnError.IrAEtiqueta;
            s.Etiqueta = Tomar().Texto;
        }

        return Fin(s);
    }

    private Instr Abrir(int r)
    {
        Tomar();
        var s = new SAbrirArchivo { Renglon = r, Ruta = Expresion() };

        if (!EsPalabra("For"))
        {
            throw Falla("falta For en Open");
        }

        Tomar();
        s.Modo = Tomar().Texto;

        while (!FinDeInstruccion && !EsPalabra("As"))
        {
            Tomar();
        }

        if (!EsPalabra("As"))
        {
            throw Falla("falta As en Open");
        }

        Tomar();
        Saltar("#");
        s.Numero = Expresion();

        while (!FinDeInstruccion)
        {
            Tomar();
        }

        return s;
    }

    private Instr Imprimir(int r)
    {
        Tomar();
        Esperar("#");
        var s = new SImprimirArchivo { Renglon = r, Numero = Expresion() };

        if (!Saltar(","))
        {
            return Fin(s);
        }

        while (!FinDeInstruccion && !EsPalabra("Else"))
        {
            if (Es(";") || Es(","))
            {
                // Un separador sin nada antes (Print #1, , x): una zona vacia.
                s.Partes.Add(new ELiteral { Valor = string.Empty, Renglon = r });
                s.Separadores.Add(Tomar().Texto[0]);
                continue;
            }

            s.Partes.Add(Expresion());

            if (Es(";") || Es(","))
            {
                s.Separadores.Add(Tomar().Texto[0]);
            }
            else
            {
                s.Separadores.Add('\0');
            }
        }

        return s;
    }

    // ------------------------------------------------------------------ expresiones

    public Expr Expresion() => Imp();

    private Expr Imp()
    {
        var a = Eqv();

        while (EsPalabra("Imp"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Imp, A = a, B = Eqv(), Renglon = r };
        }

        return a;
    }

    private Expr Eqv()
    {
        var a = Xor();

        while (EsPalabra("Eqv"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Eqv, A = a, B = Xor(), Renglon = r };
        }

        return a;
    }

    private Expr Xor()
    {
        var a = Or();

        while (EsPalabra("Xor"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Xor, A = a, B = Or(), Renglon = r };
        }

        return a;
    }

    private Expr Or()
    {
        var a = And();

        while (EsPalabra("Or"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Or, A = a, B = And(), Renglon = r };
        }

        return a;
    }

    private Expr And()
    {
        var a = Not();

        while (EsPalabra("And"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.And, A = a, B = Not(), Renglon = r };
        }

        return a;
    }

    private Expr Not()
    {
        if (EsPalabra("Not"))
        {
            var r = Tomar().Renglon;
            return new EUnaria { Op = Operador.Not, A = Not(), Renglon = r };
        }

        return Comparacion();
    }

    private Expr Comparacion()
    {
        var a = Concatenacion();

        while (true)
        {
            Operador op;

            if (Actual.Tipo == TipoPalabra.Simbolo && Comparador(Actual) is { } c)
            {
                op = c;
            }
            else if (EsPalabra("Like"))
            {
                op = Operador.Like;
            }
            else if (EsPalabra("Is"))
            {
                op = Operador.Is;
            }
            else
            {
                return a;
            }

            var r = Tomar().Renglon;
            a = new EBinaria { Op = op, A = a, B = Concatenacion(), Renglon = r };
        }
    }

    private Expr Concatenacion()
    {
        var a = Suma();

        while (Es("&"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Concatenar, A = a, B = Suma(), Renglon = r };
        }

        return a;
    }

    private Expr Suma()
    {
        var a = Modulo_();

        while (Actual.Tipo == TipoPalabra.Simbolo && (Es("+") || Es("-")))
        {
            var t = Tomar();
            a = new EBinaria { Op = t.Texto == "+" ? Operador.Mas : Operador.Menos, A = a, B = Modulo_(), Renglon = t.Renglon };
        }

        return a;
    }

    private Expr Modulo_()
    {
        var a = DivisionEntera();

        while (EsPalabra("Mod"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.Mod, A = a, B = DivisionEntera(), Renglon = r };
        }

        return a;
    }

    private Expr DivisionEntera()
    {
        var a = Producto();

        while (Es("\\"))
        {
            var r = Tomar().Renglon;
            a = new EBinaria { Op = Operador.EntreEntero, A = a, B = Producto(), Renglon = r };
        }

        return a;
    }

    private Expr Producto()
    {
        var a = Negativo();

        while (Actual.Tipo == TipoPalabra.Simbolo && (Es("*") || Es("/")))
        {
            var t = Tomar();
            a = new EBinaria { Op = t.Texto == "*" ? Operador.Por : Operador.Entre, A = a, B = Negativo(), Renglon = t.Renglon };
        }

        return a;
    }

    private Expr Negativo()
    {
        if (Actual.Tipo == TipoPalabra.Simbolo && Es("-"))
        {
            var r = Tomar().Renglon;
            return new EUnaria { Op = Operador.Negativo, A = Negativo(), Renglon = r };
        }

        if (Actual.Tipo == TipoPalabra.Simbolo && Es("+"))
        {
            Tomar();
            return Negativo();
        }

        return Potencia();
    }

    private Expr Potencia()
    {
        var a = Primario(false);

        while (Es("^"))
        {
            var r = Tomar().Renglon;
            Expr b;

            if (Es("-"))
            {
                var r2 = Tomar().Renglon;
                b = new EUnaria { Op = Operador.Negativo, A = Primario(false), Renglon = r2 };
            }
            else
            {
                b = Primario(false);
            }

            a = new EBinaria { Op = Operador.Potencia, A = a, B = b, Renglon = r };
        }

        return a;
    }

    /// <summary>
    /// Un valor con lo que lleva pegado: «ws.Cells(i, 2).Value», «Foo(1)», «.Range("A1")».
    /// En una instruccion (enInstruccion), un parentesis con espacio delante que no va seguido
    /// de «=», «.» o «(» es el primer argumento de una llamada, no un indice: «Foo (x), y».
    /// </summary>
    private Expr Primario(bool enInstruccion)
    {
        var t = Actual;
        var r = t.Renglon;
        Expr e;

        if (t.Es("."))
        {
            Tomar();
            e = new EMiembro { Nombre = NombreDeMiembro(), Renglon = r };
        }
        else if (t.Es("!") && Ver(1).Tipo == TipoPalabra.Nombre)
        {
            Tomar();
            e = new EIndice { Objeto = new EMiembro { Nombre = string.Empty, Renglon = r }, Args = { new ArgDeLlamada(new ELiteral { Valor = Tomar().Texto, Renglon = r }, null) }, Renglon = r };
        }
        else if (t.Tipo == TipoPalabra.Nombre)
        {
            switch (t.Texto.ToLowerInvariant())
            {
                case "new":
                    Tomar();
                    e = new ENuevo { Clase = NombreDeTipo(), Renglon = r };
                    break;
                case "typeof":
                {
                    Tomar();
                    var a = Primario(false);

                    if (!EsPalabra("Is"))
                    {
                        throw Falla("falta Is en TypeOf");
                    }

                    Tomar();
                    return new ETipoDe { A = a, Tipo = NombreDeTipo(), Renglon = r };
                }

                case "true":
                    Tomar();
                    e = new ELiteral { Valor = true, Renglon = r };
                    break;
                case "false":
                    Tomar();
                    e = new ELiteral { Valor = false, Renglon = r };
                    break;
                case "nothing":
                    Tomar();
                    e = new ELiteral { Valor = Nada.Valor, Renglon = r };
                    break;
                case "empty":
                    Tomar();
                    e = new ELiteral { Valor = null, Renglon = r };
                    break;
                case "null":
                    Tomar();
                    e = new ELiteral { Valor = Nulo.Valor, Renglon = r };
                    break;
                default:
                    if (Reservadas.Contains(t.Texto))
                    {
                        throw Falla("se esperaba un valor");
                    }

                    Tomar();
                    e = new ENombre { Nombre = Analizador.SinSufijo(t.Texto, out _), Renglon = r };
                    break;
            }
        }
        else if (t.Tipo is TipoPalabra.Numero or TipoPalabra.Texto or TipoPalabra.Fecha)
        {
            Tomar();
            return new ELiteral { Valor = t.Valor, Renglon = r };
        }
        else if (t.Es("("))
        {
            Tomar();
            var a = Expresion();
            Esperar(")");
            e = new EParentesis { A = a, Renglon = r };
        }
        else
        {
            throw Falla("se esperaba un valor");
        }

        while (true)
        {
            if (Es(".") && !Actual.EspacioAntes && Ver(1).Tipo == TipoPalabra.Nombre)
            {
                Tomar();
                e = new EMiembro { Objeto = e, Nombre = NombreDeMiembro(), Renglon = r };
                continue;
            }

            if (Es("!") && !Actual.EspacioAntes && Ver(1).Tipo == TipoPalabra.Nombre)
            {
                Tomar();
                e = new EIndice { Objeto = e, Args = { new ArgDeLlamada(new ELiteral { Valor = Tomar().Texto, Renglon = r }, null) }, Renglon = r };
                continue;
            }

            if (Es("("))
            {
                if (enInstruccion && Actual.EspacioAntes && e is ENombre or EMiembro)
                {
                    var despues = DespuesDelParentesis();

                    if (!(despues.Es("=") || despues.Es(".") || despues.Es("(")))
                    {
                        break;
                    }
                }

                Tomar();
                e = new EIndice { Objeto = e, Args = ValoresDeArgs(), Renglon = r };
                continue;
            }

            break;
        }

        return e;
    }

    private string NombreDeMiembro()
    {
        var t = Tomar();

        if (t.Tipo != TipoPalabra.Nombre)
        {
            throw Falla("se esperaba un nombre después del punto");
        }

        return Analizador.SinSufijo(t.Texto, out _);
    }

    /// <summary>Los argumentos entre parentesis (el «(» ya se tomo).</summary>
    private List<ArgDeLlamada> ValoresDeArgs()
    {
        var lista = new List<ArgDeLlamada>();

        if (Saltar(")"))
        {
            return lista;
        }

        while (true)
        {
            Expr? v = null;
            string? nombre = null;

            if (!Es(",") && !Es(")"))
            {
                if (Actual.Tipo == TipoPalabra.Nombre && Ver(1).Es(":="))
                {
                    nombre = Tomar().Texto;
                    Tomar();
                }

                if (EsPalabra("ByVal"))
                {
                    Tomar();
                }

                v = Expresion();
            }

            lista.Add(new ArgDeLlamada(v, nombre));

            if (Saltar(","))
            {
                continue;
            }

            Esperar(")");
            return lista;
        }
    }
}
