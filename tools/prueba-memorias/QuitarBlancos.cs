using System.Globalization;
using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Macros;

namespace CadLink.Pruebas;

// ============================================================================
//  «QUITAR RENGLONES EN BLANCO» DE CADENAS Y CASTILLOS, CON EL INTERPRETE DE CADLINK (parte de [7])
//
//  El usuario (ronda 7): «en la parte de castillos el botón que dice quitar blancos debe quitar los que no tengan t y
//  h aunque sí tenga ID; si no tiene espesor ni altura, quítalos». La macro es QuitarRenglonesEnBlanco del módulo
//  Castillos del libro (su código fuente: tools/vba/Castillos.bas; tools/castillos_quitar_blancos.py la pone en el
//  libro).
//
//  La macro borra renglones con Range.Delete. Aquí la corre el intérprete de CadLink, con el código del libro, sobre una
//  hoja de prueba (HojaFalsa) que hace con las celdas lo que hace Excel al borrar con Shift:=xlUp: las de abajo suben en esas
//  columnas y las fórmulas siguen a sus celdas (el ID de la tabla 2 es «=IF($B15="","",$B15)»: sigue a la suya de la
//  tabla 1). La hoja de prueba empieza con lo que tiene la hoja del libro (las dos tablas, B:U). Al final, la misma macro
//  en la Excel de CadLink (ExcelVba), que desde la ronda 8 también borra celdas (antes la App la mandaba a Excel).
// ============================================================================

internal static class PruebaQuitarBlancos
{
    private const string Libro = "6. Cadenas y Castillos.xlsm";
    private const string NombreHoja = "Cadenas y Castillos";

    public static void Todo(string carpetaHojas, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpetaHojas, Libro);
        var fuentes = ProyectoVba.Leer(ruta);
        var castillos = fuentes.Modulos.First(m => m.Nombre == "Castillos");

        // El .bas del repositorio es el módulo del libro: el mismo código (el .bas va en UTF-8 con LF, como los demás .bas
        // del repositorio; VBA lo guarda en el libro con CRLF).
        var raiz = Path.GetFullPath(Path.Combine(carpetaHojas, "..", "..", "..", "..", ".."));
        var bas = File.ReadAllText(Path.Combine(raiz, "tools", "vba", "Castillos.bas"), Encoding.UTF8);
        check("CADENAS: el módulo Castillos del libro tiene el código de tools/vba/Castillos.bas (salvo el fin de renglón: el libro lo guarda con CRLF)",
            castillos.Codigo.Replace("\r\n", "\n") == bas.Replace("\r\n", "\n") && castillos.Codigo.Contains("\r\n", StringComparison.Ordinal), string.Empty);

        // ---- los cuatro casos en la hoja del libro (K-1 a K-11, CC-1, CC-2, CD-1 y CI-1; renglones 30 a 34 en blanco)
        var h = HojaDelLibro(ruta);
        var (h1, h2, n) = h.Tablas();
        h.Poner(h1 + 8, 3, 15.0);                     // K-8: t sin h
        h.Poner(h1 + 9, 4, 20.0);                     // K-9: h sin t
        foreach (var (c, v) in new[] { (3, 15.0), (4, 15.0), (5, 2.0), (6, 200.0), (8, 4.0), (9, 3.0) })
        {
            h.Poner(h1 + 16, c, v);                   // renglón 30: sin ID, con datos
        }

        var antes = h.Ids(h1, n);
        var corrida = Correr(castillos, h);
        var (f1, f2, n2) = h.Tablas();
        var tabla1 = h.Ids(f1, n2);
        var tabla2 = h.Ids(f2, n2);
        var esperado = new[] { "K-1", "K-2", "K-3", "K-4", "K-5", "K-6", "K-8", "K-9", "CC-1", "CC-2", "CD-1", "CI-1" };
        Console.WriteLine($"        antes ({n}): {string.Join(" ", antes.Select(x => x.Length == 0 ? "·" : x))}");
        Console.WriteLine($"        después ({n2}): {string.Join(" ", tabla1)} · borrados: {string.Join(" ", h.Borrados)}");
        check("CADENAS, «Quitar renglones en blanco» con el intérprete de CadLink: termina sin error",
            corrida is null && h.ScreenUpdating, corrida ?? string.Empty);
        check($"quita los K con ID y sin t ni h (K-7, K-10 y K-11), el renglón sin ID aunque tenga datos (el 30) y los vacíos (31 a 34); se quedan K-8 (t sin h) y K-9 (h sin t): quedan {n2} de {n}",
            tabla1.SequenceEqual(esperado) && n2 == esperado.Length && h.Texto(f1 + 7, 3) == "15" && h.Texto(f1 + 7, 4).Length == 0
            && h.Texto(f1 + 8, 4) == "20" && h.Texto(f1 + 8, 3).Length == 0,
            string.Join(" ", tabla1));
        check("y la tabla 2 queda con los mismos renglones, en el mismo orden (su ID sigue al de la tabla 1, sin #REF!), justo debajo de la tabla 1",
            tabla2.SequenceEqual(esperado) && f2 == f1 + n2 + 3 && f1 == h1 && h.Texto(f2, 2) == "ID" && h.Texto(f2 + n2 + 1, 2).Length == 0,
            $"{string.Join(" ", tabla2)} · encabezados en {f1} y {f2}");
        check("borra en las dos tablas a la vez y de abajo hacia arriba: cada renglón de la tabla 1 después del suyo de la tabla 2, solo de B a N",
            h.Borrados.Count == 2 * (n - n2) && h.Borrados.All(b => b.StartsWith("B", StringComparison.Ordinal) && b.Contains(":N", StringComparison.Ordinal))
            && h.Borrados.Take(2).SequenceEqual(new[] { $"B{h2 + n}:N{h2 + n}", $"B{h1 + n}:N{h1 + n}" }),
            string.Join(" ", h.Borrados));
        check("y los altos de los renglones quedan como en el formato (Altos): 38 los encabezados, 14.25 los de las tablas",
            h.Alto(f1) == 38 && h.Alto(f2) == 38 && Enumerable.Range(1, n2).All(k => h.Alto(f1 + k) == 14.25 && h.Alto(f2 + k) == 14.25),
            $"{h.Alto(f1)} · {h.Alto(f1 + 1)} · {h.Alto(f2)}");

        // ---- sin ningún renglón con t o h: deja uno, como antes
        var vacia = HojaDelLibro(ruta);
        var (v1, _, vn) = vacia.Tablas();
        for (var k = 1; k <= vn; k++)
        {
            vacia.Poner(v1 + k, 3, null);
            vacia.Poner(v1 + k, 4, null);
        }

        var corrida2 = Correr(castillos, vacia);
        var (w1, w2, wn) = vacia.Tablas();
        check("si ningún renglón tiene t ni h, deja uno (el primero, K-1) en las dos tablas, como antes",
            corrida2 is null && wn == 1 && vacia.Ids(w1, 1).SequenceEqual(new[] { "K-1" }) && vacia.Ids(w2, 1).SequenceEqual(new[] { "K-1" }),
            $"{corrida2} · {wn}: {string.Join(" ", vacia.Ids(w1, wn))}");

        // ---- en CadLink sin Excel (ronda 8: ningún botón abre Excel): la Excel de CadLink borra las celdas como Excel
        // (LibroCalculoCeldas.cs, RangoVba.Recorrer.cs) y la macro termina, con lo mismo que la hoja de prueba sobre la
        // plantilla tal cual (K-7 a K-11 no tienen t ni h; los renglones 30 a 34 no tienen ID).
        var dir = Path.Combine(Path.GetTempPath(), "prueba-macros");
        Directory.CreateDirectory(dir);
        var copia = Path.Combine(dir, "quitar-blancos.xlsm");
        File.Copy(ruta, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var r = MacrosDelLibro.Leer(copia).Correr("QuitarRenglonesEnBlanco", calc, CadLink.Memorias.Excel.LibroConFormato.Abrir(copia), copia,
            new PruebaMacros.AnfitrionDePrueba(), NombreHoja);
        var quedan = Enumerable.Range(h1 + 1, 10).Select(f => Convert.ToString(calc.Valor(NombreHoja, f, 2), CultureInfo.InvariantCulture)).ToList();
        var deLaTabla2 = Enumerable.Range(h1 + 10 + 4, 10).Select(f => Convert.ToString(calc.Valor(NombreHoja, f, 2), CultureInfo.InvariantCulture)).ToList();
        var esperados = new[] { "K-1", "K-2", "K-3", "K-4", "K-5", "K-6", "CC-1", "CC-2", "CD-1", "CI-1" };
        check($"en la Excel de CadLink (sin Excel) la macro termina y deja lo mismo que Excel: {string.Join(" ", quedan)} en las dos tablas",
            r.Estado == EstadoMacro.Terminada && quedan.SequenceEqual(esperados) && deLaTabla2.SequenceEqual(esperados), $"{r.Estado} · {r.Mensaje} · {r.Donde} · {string.Join(" ", deLaTabla2)}");
    }

    /// <summary>Corre QuitarRenglonesEnBlanco del módulo con la hoja de prueba; el error, si lo hubo.</summary>
    private static string? Correr(ModuloFuente castillos, HojaFalsa hoja)
    {
        string? falla = null;
        var hilo = new Thread(() =>
        {
            try
            {
                var mod = Analizador.Leer(castillos.Nombre, castillos.Codigo, castillos.EsDocumento);
                var it = new Interprete(new[] { mod }, new PruebaMacros.AnfitrionDePrueba()) { Excel = new ExcelFalso(hoja) };
                it.Correr("QuitarRenglonesEnBlanco");
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 64 * 1024 * 1024);
        hilo.Start();
        hilo.Join();
        return falla;
    }

    /// <summary>La hoja de prueba con lo que tiene la del libro en B:U (los valores; el ID de la tabla 2, ligado al de la tabla 1).</summary>
    private static HojaFalsa HojaDelLibro(string ruta)
    {
        var calc = LibroCalculo.Abrir(ruta);
        var h = new HojaFalsa(NombreHoja);
        var valores = calc.Valores(NombreHoja, new CadLink.Memorias.Excel.RangoCeldas(1, 2, 120, 21));

        foreach (var ((f, c), v) in valores)
        {
            h.Poner(f, c, v is string s && s.Length == 0 ? null : v);
        }

        var (h1, h2, n) = h.Tablas();

        for (var k = 1; k <= n; k++)
        {
            if (calc.EsFormula(NombreHoja, h2 + k, 2))
            {
                h.Ligar(h2 + k, 2, h1 + k, 2);
            }
        }

        return h;
    }

    // ================================================================ la hoja de prueba

    /// <summary>Una celda: su valor, o la celda que toma (una fórmula como «=IF($B15="","",$B15)»). Se mueve con su contenido.</summary>
    private sealed class CeldaFalsa
    {
        public object? Valor { get; set; }

        public CeldaFalsa? Liga { get; set; }

        public bool Borrada { get; set; }

        public string Texto => Liga is { } l ? (l.Borrada ? "#REF!" : l.Texto) : Valor is null ? string.Empty : Vba.ACadena(Valor);
    }

    /// <summary>Lo que la macro ve de la hoja: Cells, Range, Rows, StandardHeight. Range.Delete Shift:=xlUp mueve las celdas como Excel.</summary>
    private sealed class HojaFalsa : ObjetoVba
    {
        private readonly Dictionary<(int F, int C), CeldaFalsa> _celdas = new();
        private readonly Dictionary<int, double> _altos = new();

        public HojaFalsa(string nombre) => Nombre = nombre;

        public string Nombre { get; }

        public bool ScreenUpdating { get; set; } = true;

        public List<string> Borrados { get; } = new();

        public override string Tipo => "Worksheet";

        public void Poner(int f, int c, object? v)
        {
            if (v is null)
            {
                _celdas.Remove((f, c));
                return;
            }

            Celda(f, c).Valor = v;
            Celda(f, c).Liga = null;
        }

        public void Ligar(int f, int c, int fa, int ca) => Celda(f, c).Liga = Celda(fa, ca);

        public string Texto(int f, int c) => _celdas.TryGetValue((f, c), out var x) ? x.Texto : string.Empty;

        public double Alto(int f) => _altos.GetValueOrDefault(f, 15);

        public bool RenglonVacio(int f) => !_celdas.Any(kv => kv.Key.F == f && kv.Value.Texto.Length > 0);

        /// <summary>Los encabezados «ID» de las dos tablas y los renglones de cada una (como Tablas() de la macro).</summary>
        public (int H1, int H2, int N) Tablas()
        {
            var ids = Enumerable.Range(1, 200).Where(f => Texto(f, 2).Trim() == "ID").Take(2).ToList();
            return ids.Count == 2 ? (ids[0], ids[1], ids[1] - ids[0] - 3) : (0, 0, 0);
        }

        public List<string> Ids(int encabezado, int n) => Enumerable.Range(encabezado + 1, n).Select(f => Texto(f, 2)).ToList();

        private CeldaFalsa Celda(int f, int c)
        {
            if (!_celdas.TryGetValue((f, c), out var x))
            {
                _celdas[(f, c)] = x = new CeldaFalsa();
            }

            return x;
        }

        /// <summary>Range.Delete Shift:=xlUp: las celdas se quitan y las de abajo, en esas columnas, suben.</summary>
        public void Borrar(int f1, int c1, int f2, int c2)
        {
            var alto = f2 - f1 + 1;
            var ultimo = _celdas.Keys.Select(k => k.F).DefaultIfEmpty(0).Max();

            for (var c = c1; c <= c2; c++)
            {
                for (var f = f1; f <= f2; f++)
                {
                    if (_celdas.Remove((f, c), out var x))
                    {
                        x.Borrada = true;
                    }
                }

                for (var f = f2 + 1; f <= ultimo; f++)
                {
                    if (_celdas.Remove((f, c), out var x))
                    {
                        _celdas[(f - alto, c)] = x;
                    }
                }
            }

            Borrados.Add($"{CadLink.Memorias.Excel.LibroConFormato.NombreColumna(c1)}{f1}:{CadLink.Memorias.Excel.LibroConFormato.NombreColumna(c2)}{f2}");
        }

        public override object? Leer(string miembro, ArgsVba args)
        {
            switch (miembro.ToLowerInvariant())
            {
                case "cells":
                    return new RangoFalso(this, Entero(args, 0, "RowIndex"), Entero(args, 1, "ColumnIndex"));
                case "range" when args[0] is RangoFalso a && args[1] is RangoFalso b:
                    return new RangoFalso(this, Math.Min(a.F1, b.F1), Math.Min(a.C1, b.C1), Math.Max(a.F2, b.F2), Math.Max(a.C2, b.C2));
                case "rows":
                    return new RenglonFalso(this, Entero(args, 0, "Index"));
                case "standardheight":
                    return 15.0;
                case "name":
                    return Nombre;
                default:
                    throw NoAdmite(miembro);
            }
        }

        public void PonerAlto(int f, double alto) => _altos[f] = alto;
    }

    /// <summary>Un rango de la hoja de prueba: Text, Value, ClearContents y Delete Shift:=xlUp.</summary>
    private sealed class RangoFalso : ObjetoVba
    {
        private readonly HojaFalsa _h;

        public RangoFalso(HojaFalsa h, int f, int c)
            : this(h, f, c, f, c)
        {
        }

        public RangoFalso(HojaFalsa h, int f1, int c1, int f2, int c2)
        {
            _h = h;
            (F1, C1, F2, C2) = (f1, c1, f2, c2);
        }

        public int F1 { get; }

        public int C1 { get; }

        public int F2 { get; }

        public int C2 { get; }

        public override string Tipo => "Range";

        public override bool TienePorOmision => true;

        public override object? Leer(string miembro, ArgsVba args)
        {
            switch (miembro.ToLowerInvariant())
            {
                case "":
                case "value":
                case "text":
                    return _h.Texto(F1, C1);
                case "row":
                    return F1;
                case "column":
                    return C1;
                case "delete":
                    // Solo como la usa la macro: hacia arriba (xlUp = -4162, xlShiftUp).
                    if (args.Arg(0, "Shift") is var s && s is not Ausente && Vba.ALong(s) != -4162)
                    {
                        throw new ErrorVba(1004, "la hoja de prueba solo borra hacia arriba");
                    }

                    _h.Borrar(F1, C1, F2, C2);
                    return null;
                case "clearcontents":
                    for (var f = F1; f <= F2; f++)
                    {
                        for (var c = C1; c <= C2; c++)
                        {
                            _h.Poner(f, c, null);
                        }
                    }

                    return null;
                default:
                    throw NoAdmite(miembro);
            }
        }

        public override void Escribir(string miembro, ArgsVba args, object? valor)
        {
            if (miembro.Length == 0 || miembro.Equals("value", StringComparison.OrdinalIgnoreCase))
            {
                _h.Poner(F1, C1, valor);
                return;
            }

            throw NoAdmite(miembro);
        }
    }

    /// <summary>Un renglón de la hoja de prueba: su alto.</summary>
    private sealed class RenglonFalso : ObjetoVba
    {
        private readonly HojaFalsa _h;

        public RenglonFalso(HojaFalsa h, int f)
        {
            _h = h;
            F = f;
        }

        public int F { get; }

        public override string Tipo => "Range";

        public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
        {
            "rowheight" => _h.Alto(F),
            "row" => F,
            _ => throw NoAdmite(miembro),
        };

        public override void Escribir(string miembro, ArgsVba args, object? valor)
        {
            if (!miembro.Equals("rowheight", StringComparison.OrdinalIgnoreCase))
            {
                throw NoAdmite(miembro);
            }

            _h.PonerAlto(F, Vba.ADouble(valor));
        }
    }

    /// <summary>Application, ThisWorkbook, Worksheets y ActiveSheet de la hoja de prueba, y WorksheetFunction.CountA.</summary>
    private sealed class ExcelFalso : ObjetoVba
    {
        private readonly HojaFalsa _h;

        public ExcelFalso(HojaFalsa h) => _h = h;

        public override string Tipo => "Application";

        public override bool Tiene(string miembro) => miembro.ToLowerInvariant() is "application" or "thisworkbook" or "activeworkbook" or "activesheet" or "worksheets";

        public override object? Leer(string miembro, ArgsVba args)
        {
            switch (miembro.ToLowerInvariant())
            {
                case "application":
                case "thisworkbook":
                case "activeworkbook":
                    return this;
                case "activesheet":
                    return _h;
                case "worksheets" when args.Count == 1 && string.Equals(Vba.ACadena(args[0]), _h.Nombre, StringComparison.OrdinalIgnoreCase):
                    return _h;
                case "worksheets":
                    throw new ErrorVba(9);
                case "worksheetfunction":
                    return this;
                case "counta":
                    return args.Todos().Sum(a => a is RenglonFalso r ? (_h.RenglonVacio(r.F) ? 0 : 1) : a is RangoFalso x ? (_h.Texto(x.F1, x.C1).Length > 0 ? 1 : 0) : 1);
                case "screenupdating":
                    return _h.ScreenUpdating;
                default:
                    throw NoAdmite(miembro);
            }
        }

        public override void Escribir(string miembro, ArgsVba args, object? valor)
        {
            if (!miembro.Equals("screenupdating", StringComparison.OrdinalIgnoreCase))
            {
                throw NoAdmite(miembro);
            }

            _h.ScreenUpdating = Vba.ABooleano(valor);
        }
    }
}
