using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  Range.Insert / Range.Delete (y EntireRow.Insert, EntireColumn.Delete...), SIN EXCEL
//
//  El calculo recorre celdas, formulas, nombres y listas (Calculo/LibroCalculoCeldas.cs); aqui se recorre
//  lo de formato de la hoja como lo hace Excel: el estilo de cada celda se va con ella (las insertadas
//  toman el de arriba, o el de la izquierda, salvo CopyOrigin:=xlFormatFromRightOrBelow), las celdas
//  combinadas, las validaciones, el formato condicional y las series de las graficas que hizo la macro;
//  con renglones o columnas enteros, tambien los altos y los anchos, y lo oculto. Si el corrimiento
//  partiria una celda combinada, Excel no lo hace (error 1004) y CadLink tampoco.
// ============================================================================

public sealed partial class RangoVba
{
    private const int XlDown = -4121;
    private const int XlToRight = -4161;
    private const int XlUp = -4162;
    private const int XlToLeft = -4159;

    /// <summary>Insert (insertar = true) o Delete del rango, con Shift:= o como decide Excel por su forma.</summary>
    private object? InsertarOBorrar(ArgsVba args, bool insertar)
    {
        if (Areas.Length > 1)
        {
            throw new NoSoportadoEnCadLink($"insertar o borrar un rango de varias áreas (Range.{(insertar ? "Insert" : "Delete")})");
        }

        var enteroF = Modo == ModoRango.Filas || EsRenglonCompleto;
        var enteroC = Modo == ModoRango.Columnas || EsColumnaCompleta;
        bool vertical;

        if (enteroF)
        {
            vertical = true;
        }
        else if (enteroC)
        {
            vertical = false;
        }
        else if (args.Hay(0, "Shift"))
        {
            var shift = Vba.ALong(args.Arg(0, "Shift"));
            vertical = shift is XlDown or XlUp;

            if (shift is not (XlDown or XlUp or XlToRight or XlToLeft))
            {
                throw new ErrorVba(1004, "Shift no es xlDown, xlUp, xlToRight ni xlToLeft.");
            }
        }
        else
        {
            // Sin Shift, Excel decide por la forma: un rango mas ancho que alto recorre hacia abajo (o arriba).
            vertical = A.Columnas >= A.Filas;
        }

        var cuantos = vertical ? A.Filas : A.Columnas;
        var op = vertical
            ? new Corrimiento(Hoja.Nombre, true, A.Fila1, insertar ? cuantos : -cuantos, enteroF ? 1 : A.Columna1, enteroF ? ExcelVba.MaxColumnas : A.Columna2)
            : new Corrimiento(Hoja.Nombre, false, A.Columna1, insertar ? cuantos : -cuantos, enteroC ? 1 : A.Fila1, enteroC ? ExcelVba.MaxFilas : A.Fila2);

        // Una combinada que toca la franja sin estar toda adentro se partiria: Excel no lo hace.
        foreach (var m in Combinadas())
        {
            var toca = op.Vertical ? m.Fila2 >= op.Desde && m.Columna2 >= op.Banda1 && m.Columna1 <= op.Banda2 : m.Columna2 >= op.Desde && m.Fila2 >= op.Banda1 && m.Fila1 <= op.Banda2;
            var adentro = op.Vertical ? op.EnLaBanda(m.Columna1, m.Columna2) : op.EnLaBanda(m.Fila1, m.Fila2);
            var cruzaElBorrado = !insertar && (op.Vertical
                ? m.Fila1 < op.Desde - op.Cuantos && m.Fila2 >= op.Desde && (m.Fila1 < op.Desde || m.Fila2 > op.Desde - op.Cuantos - 1)
                : m.Columna1 < op.Desde - op.Cuantos && m.Columna2 >= op.Desde && (m.Columna1 < op.Desde || m.Columna2 > op.Desde - op.Cuantos - 1));
            var cruzaElInsertado = insertar && (op.Vertical ? m.Fila1 < op.Desde && m.Fila2 >= op.Desde : m.Columna1 < op.Desde && m.Columna2 >= op.Desde) && !enteroF && !enteroC;

            if (toca && (!adentro || cruzaElBorrado || cruzaElInsertado))
            {
                throw new ErrorVba(1004, "No se puede hacer eso a una celda combinada.");
            }
        }

        var desdeAbajo = insertar && args.Hay(1, "CopyOrigin") && Vba.ALong(args.Arg(1, "CopyOrigin")) == 1;
        RecorrerFormato(op, desdeAbajo);
        X.Calculo.Recorrer(Hoja.Calculo, op);
        X.Calculo.HayCambiosDeMacro();

        // Delete devuelve True en Excel; Insert, True.
        return true;
    }

    private void RecorrerFormato(Corrimiento op, bool formatoDeAbajo)
    {
        var ch = CambiosDeHoja;
        var lim = Limites(Hoja);
        var n = Math.Abs(op.Cuantos);

        // Hasta donde llega lo que hay en la hoja (celdas, estilos), y un poco mas para lo que se recorre.
        var hasta = (op.Vertical ? Math.Max(lim.F2, ch.Estilos.Keys.Select(k => k.Fila).DefaultIfEmpty(0).Max()) : Math.Max(lim.C2, ch.Estilos.Keys.Select(k => k.Columna).DefaultIfEmpty(0).Max())) + n + 1;
        var banda1 = op.Banda1;
        var banda2 = Math.Min(op.Banda2, (op.Vertical ? Math.Max(lim.C2, 1) : Math.Max(lim.F2, 1)) + 1);
        var tope = op.Vertical ? ExcelVba.MaxFilas : ExcelVba.MaxColumnas;
        hasta = Math.Min(hasta, tope);

        (int F, int C) Pos(int largo, int ancho) => op.Vertical ? (largo, ancho) : (ancho, largo);

        // Los estilos de la franja antes de recorrer.
        var antes = new Dictionary<(int, int), int>();

        for (var x = op.Desde; x <= hasta; x++)
        {
            for (var b = banda1; b <= banda2; b++)
            {
                var (f, c) = Pos(x, b);
                antes[(f, c)] = IndiceDeEstilo(f, c);
            }
        }

        // El de mas alla de lo usado: el de la columna (o el renglon), el que tomaria una celda nueva.
        int Fuera(int b)
        {
            var (f, c) = Pos(hasta + 1, b);
            return Hoja.Formato?.EstiloEn(f, c) ?? 0;
        }

        for (var x = op.Desde; x <= hasta; x++)
        {
            for (var b = banda1; b <= banda2; b++)
            {
                int estilo;

                if (op.Cuantos > 0)
                {
                    if (x < op.Desde + n)
                    {
                        // Las insertadas: con el formato de arriba (o de la izquierda), o el de abajo si lo piden.
                        var origen = formatoDeAbajo || op.Desde == 1 ? op.Desde : op.Desde - 1;
                        var (fo, co) = Pos(origen, b);
                        estilo = origen >= op.Desde ? antes.GetValueOrDefault((fo, co), 0) : IndiceDeEstilo(fo, co);
                    }
                    else
                    {
                        estilo = antes.GetValueOrDefault(Pos(x - n, b), 0);
                    }
                }
                else
                {
                    estilo = x + n <= hasta ? antes.GetValueOrDefault(Pos(x + n, b), 0) : Fuera(b);
                }

                var p = Pos(x, b);

                if (estilo != (Hoja.Formato?.EstiloEn(p.F, p.C) ?? 0) || ch.Estilos.ContainsKey(p))
                {
                    ch.Estilos[p] = estilo;
                }
            }
        }

        // Renglones o columnas enteros: sus altos (anchos) y lo oculto se van con ellos.
        if (op.Entero)
        {
            for (var x = op.Cuantos > 0 ? hasta : op.Desde; op.Cuantos > 0 ? x >= op.Desde : x <= hasta; x += op.Cuantos > 0 ? -1 : 1)
            {
                var de = op.Cuantos > 0 ? (x - n >= op.Desde ? x - n : op.Desde - 1) : x + n;

                if (op.Vertical)
                {
                    var oculta = de >= 1 && FilaOculta(de);
                    double? alto = de >= 1 && ch.Altos.TryGetValue(de, out var a0) ? a0 : de >= 1 && Hoja.Formato?.Altos.TryGetValue(de, out var a1) == true ? a1 : null;
                    ch.Altos[x] = alto;
                    ch.FilasOcultas[x] = oculta;
                }
                else
                {
                    var oculta = de >= 1 && ColumnaOculta(de);
                    ch.Anchos[x] = de >= 1 ? AnchoGuardado(de) : Hoja.Formato?.AnchoPorOmision ?? 9.140625;
                    ch.ColumnasOcultas[x] = oculta;
                }
            }
        }

        // Las combinadas.
        var comb = CombinadasParaCambiar();

        for (var i = comb.Count - 1; i >= 0; i--)
        {
            if (LibroCalculo.MoverRango(comb[i], op) is { } nr && nr.Filas * nr.Columnas > 1)
            {
                comb[i] = nr;
            }
            else
            {
                comb.RemoveAt(i);
            }
        }

        // Las validaciones (sus celdas y sus formulas).
        ch.Validaciones ??= ValidacionDeHoja.Leer(X.XmlDeHoja(Hoja.Nombre));

        foreach (var v in ch.Validaciones)
        {
            v.Rangos = v.Rangos.Select(r => LibroCalculo.MoverRango(r, op)).OfType<RangoCeldas>().ToList();
            v.Formula1 = v.Formula1 is null ? null : LibroCalculo.AjustarReferencias(v.Formula1, Hoja.Nombre, op);
            v.Formula2 = v.Formula2 is null ? null : LibroCalculo.AjustarReferencias(v.Formula2, Hoja.Nombre, op);
        }

        ch.Validaciones.RemoveAll(v => v.Rangos.Count == 0);

        // El formato condicional (sus celdas y sus formulas, tambien en las reglas que ya traia la hoja).
        ch.Condicionales ??= ReglaCondicional.Leer(X.XmlDeHoja(Hoja.Nombre));

        foreach (var r in ch.Condicionales)
        {
            r.Rangos = r.Rangos.Select(x => LibroCalculo.MoverRango(x, op)).OfType<RangoCeldas>().ToList();

            for (var i = 0; i < r.Formulas.Count; i++)
            {
                r.Formulas[i] = LibroCalculo.AjustarReferencias(r.Formulas[i], Hoja.Nombre, op);
            }

            if (r.XmlDeLaHoja is { } o)
            {
                r.XmlDeLaHoja = Regex.Replace(o, "<formula>(.*?)</formula>", m =>
                    "<formula>" + System.Security.SecurityElement.Escape(LibroCalculo.AjustarReferencias(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value), Hoja.Nombre, op)) + "</formula>",
                    RegexOptions.Singleline);
            }
        }

        ch.Condicionales.RemoveAll(r => r.Rangos.Count == 0);

        // Las series de las graficas que hizo la macro (las que traia el libro conservan las suyas).
        foreach (var hoja in X.CambiosSiHay?.Hojas.Values ?? Enumerable.Empty<CambiosDeHoja>())
        {
            foreach (var s in hoja.Graficas?.Where(g => g.ParteDelArchivo is null || g.Cambio).SelectMany(g => g.Series) ?? Enumerable.Empty<SerieDeMacro>())
            {
                s.RefX = s.RefX is null ? null : LibroCalculo.AjustarReferencias(s.RefX, null, op);
                s.RefY = s.RefY is null ? null : LibroCalculo.AjustarReferencias(s.RefY, null, op);
            }
        }
    }
}
